shader_type canvas_item;

// Pixel-art rain drawn over the world and under the HUD (World/Weather, CanvasLayer 1).
// No textures: the streaks and the ground splashes are math on a snapped art
// pixel grid (`pixel_size` screen px = 1 art px), so they match the pixel art
// and follow the camera zoom.
//
// Blending with the day/night system (Script/DayNightCycle.cs):
// - `tint` is the same final tint the world uses (day/night colour x rain
//   darkening), so the rain keeps the colour of the scene at any time of day.
// - `rain` (0..1) is the rain strength: it fades the rain in and out, sets the
//   number of drop columns and the splash strength.
// - `rain_time` is an own clock in seconds (never jumps like TIME can).
// - `cam_center` and `ground_y` put the ground splashes on the ground line.

// Rain strength: 0 = off, 1 = heavy.
uniform float rain : hint_range(0.0, 1.0) = 0.0;
uniform float rain_time = 0.0;
uniform float pixel_size : hint_range(1.0, 8.0) = 3.0;
// Day/night colour with the rain darkening, same as the world tint (raw sRGB).
uniform vec4 tint = vec4(1.0, 1.0, 1.0, 1.0);
uniform vec3 rain_color = vec3(0.78, 0.86, 0.96);
// Sideways lean of the falling streaks: art px sideways per art px down.
uniform float wind : hint_range(-1.0, 1.0) = 0.22;
// World point at the screen centre, set by Script/DayNightCycle.cs.
uniform vec2 cam_center = vec2(0.0, 0.0);
// World row of the ground line where the splashes land.
uniform float ground_y = 63.0;
// Surfaces the rain also splashes on (player, NPCs, store table): top world x0,
// x1, top world y, seed. Filled by Script/DayNightCycle.cs. Off while hit_count = 0.
uniform int hit_count = 0;
uniform vec4 hit_data[16];

float hash11(float p) {
	p = fract(p * 0.1031);
	p *= p + 33.33;
	p *= p + p;
	return fract(p);
}

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

// One rain layer: 1 px wide slanted streaks falling down the screen.
// col_w  = width of a drop column in art px
// chance = share of columns that carry a drop
// speed  = fall speed in art px/s
// len    = streak length in art px
// cell_h = average vertical gap between drops in a column (art px)
// Returns (x = coverage 0..1, y = per-drop brightness 0..1).
vec2 rain_layer(vec2 art, float t, float col_w, float chance, float speed, float len, float cell_h, float seed) {
	// Shear x by depth: a streak is a clean 1 px line that steps sideways with pixel rows.
	float sx = art.x - art.y * wind;
	float col = floor(sx / col_w);
	float fx = sx - col * col_w;
	if (hash21(vec2(col, seed)) >= chance) return vec2(0.0);
	// Each column falls at its own speed, in its own vertical repeat.
	float v = speed * mix(0.85, 1.20, hash11(col * 1.7 + seed));
	float gap = cell_h * mix(0.80, 1.25, hash11(col * 2.3 + seed + 4.0));
	float fy = mod(art.y - t * v + hash11(col + seed + 9.0) * gap, gap);
	float streak = step(fy, len) * step(fx, 1.0);
	float bright = mix(0.55, 1.0, hash11(col * 3.1 + seed + 2.0));
	return vec2(streak, bright);
}

void fragment() {
	vec4 out_col = vec4(0.0);
	if (rain > 0.001) {
		// Screen position snapped to the centre of its art pixel block.
		vec2 sp = (floor(FRAGCOORD.xy / pixel_size) + 0.5) * pixel_size;
		vec2 view_px = 1.0 / SCREEN_PIXEL_SIZE;
		vec2 art_px = (sp - 0.5 * view_px) / pixel_size; // art px from the screen centre
		vec2 art = floor(art_px + 4096.0);                // whole art pixels

		float vis = smoothstep(0.0, 0.25, rain);               // fade the drops in from nothing
		vec3 rc = rain_color * mix(vec3(1.0), tint.rgb, 0.85); // rain colour in the scene light

		// Three layers: far (short, dim, slow) to near (long, bright, fast).
		vec2 l1 = rain_layer(art, rain_time, 12.0, 0.30 * rain, 130.0, 3.0, 46.0, 1.0);
		vec2 l2 = rain_layer(art, rain_time, 19.0, 0.34 * rain, 175.0, 4.0, 58.0, 2.0);
		vec2 l3 = rain_layer(art, rain_time, 30.0, 0.38 * rain, 225.0, 6.0, 74.0, 3.0);
		float a1 = l1.x * l1.y * 0.26 * vis;
		float a2 = l2.x * l2.y * 0.38 * vis;
		float a3 = l3.x * l3.y * 0.52 * vis;

		// Composite back to front (premultiplied).
		vec3 prem = vec3(0.0);
		float acc = 0.0;
		prem = prem * (1.0 - a1) + rc * a1;
		acc = acc * (1.0 - a1) + a1;
		prem = prem * (1.0 - a2) + rc * a2;
		acc = acc * (1.0 - a2) + a2;
		prem = prem * (1.0 - a3) + rc * a3;
		acc = acc * (1.0 - a3) + a3;

		// Ground splashes: short ticks where the drops land on the ground line.
		// World rows: d = 1 is the top ground pixel row, d = 2 is one row above it.
		float world_row = floor(cam_center.y + art_px.y);
		float d = floor(ground_y) - world_row;
		// Cells of 6 world art px along x; each splashes in its own short cycle.
		float world_col = floor(cam_center.x + art_px.x);
		float ci = floor(world_col / 6.0);
		float local = world_col - ci * 6.0;
		float sh = hash21(vec2(ci, 3.7));
		float rate = mix(0.65, 0.95, hash21(vec2(ci, 9.1)));
		float cyc = fract(rain_time * rate + sh * 7.0);
		float has_splash = step(sh, 0.80);
		// Flat 2 px tick on the ground, then two 1 px specks that bounce up.
		float tick = step(cyc, 0.16) * step(1.0, local) * step(local, 2.0) * step(abs(d - 1.0), 0.5);
		float speck = step(0.16, cyc) * step(cyc, 0.34)
			* (step(abs(local - 0.0), 0.5) + step(abs(local - 3.0), 0.5))
			* step(abs(d - 2.0), 0.5);
		float sa = has_splash * (tick + speck * 0.7) * 0.55 * rain * vis;
		vec3 sc = mix(rc, vec3(1.0), 0.35);

		// Hits on bodies and the table: the same tick and bouncing specks on the
		// top edge of each surface (row 0 = its top pixel row, row 1 = one row above).
		for (int i = 0; i < hit_count; i++) {
			vec4 h = hit_data[i];
			float c_in = world_col - floor(h.x);
			if (c_in < 0.0 || world_col > floor(h.y)) continue;
			float hit_row = floor(h.z) - world_row;
			if (hit_row < -0.5 || hit_row > 1.5) continue;
			float hi = floor(c_in / 6.0);
			float hl = c_in - hi * 6.0;
			float hs = hash21(vec2(hi + h.w * 17.0, 3.7 + h.w * 5.0));
			float hr = mix(0.65, 0.95, hash21(vec2(hi + h.w * 11.0, 9.1)));
			float hc = fract(rain_time * hr + hs * 7.0);
			float h_has = step(hs, 0.80);
			float h_tick = step(hc, 0.16) * step(1.0, hl) * step(hl, 2.0) * step(abs(hit_row), 0.5);
			float h_speck = step(0.16, hc) * step(hc, 0.34)
				* (step(abs(hl - 0.0), 0.5) + step(abs(hl - 3.0), 0.5))
				* step(abs(hit_row - 1.0), 0.5);
			sa = max(sa, h_has * (h_tick + h_speck * 0.7) * 0.55 * rain * vis);
		}
		prem = prem * (1.0 - sa) + sc * sa;
		acc = acc * (1.0 - sa) + sa;

		out_col = vec4(prem / max(acc, 0.0001), clamp(acc, 0.0, 1.0));
	}
	COLOR = out_col;
}
