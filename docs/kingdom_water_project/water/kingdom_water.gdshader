shader_type canvas_item;
// unshaded: the screen we sample is ALREADY lit and tinted by CanvasModulate.
// Without this the water gets darkened a second time at night.
render_mode unshaded;

uniform sampler2D screen_tex : hint_screen_texture, filter_nearest, repeat_disable;

group_uniforms mirror;
uniform float reflection_stretch : hint_range(0.5, 2.0) = 1.0; // 1 = true mirror, >1 squashes
uniform float reflectivity : hint_range(0.0, 1.0) = 0.55;
uniform float deep_fade : hint_range(0.0, 1.0) = 0.6;          // reflectivity lost at the bottom
uniform float fade_depth = 90.0;                              // world px

group_uniforms color;
uniform vec3 water_color : source_color = vec3(0.23, 0.33, 0.33);
uniform vec3 deep_color : source_color = vec3(0.08, 0.13, 0.17);
uniform vec3 edge_color : source_color = vec3(0.62, 0.74, 0.70);
uniform vec3 ambient : source_color = vec3(1.0);              // set from CanvasModulate

group_uniforms ripples;
uniform float wind : hint_range(0.0, 1.0) = 0.3;
uniform vec2 amplitude = vec2(5.0, 3.0);                      // world px at full wind
uniform vec2 ripple_size = vec2(28.0, 3.0);                   // wide and flat
uniform float ripple_speed = 7.0;                             // noise rows per second
uniform float anim_fps = 10.0;                                // stepped, hand-animated feel
uniform float calm_band = 24.0;                               // ripples grow over this depth

group_uniforms glints;
uniform float glint_amount : hint_range(0.0, 1.0) = 0.35;

group_uniforms;
// Filled by kingdom_water.gd. World units.
uniform int light_count = 0;
uniform vec4 light_data[16];   // x, height above waterline, strength, half width
uniform vec3 light_tint[16];
uniform int splash_count = 0;
uniform vec3 splash_data[8];   // x, depth, age in seconds

varying vec2 world_pos;
varying float depth;           // world px below the waterline
varying vec2 px;               // size of one world px in SCREEN_UV units

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
	depth = VERTEX.y;
	// A direction (w = 0) gives scale only, so this survives zoom, stretch and resolution.
	// Assumes the camera and the water are not rotated.
	px = abs((SCREEN_MATRIX * CANVAS_MATRIX * vec4(1.0, 1.0, 0.0, 0.0)).xy) * 0.5;
}

float hash(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

float vnoise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x),
			   mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}

void fragment() {
	float t = floor(TIME * anim_fps) / anim_fps;
	float row = floor(depth);
	float wx = floor(world_pos.x);
	float grow = smoothstep(0.0, calm_band, depth);
	float gust = mix(0.35, 1.5, wind);

	// 1. Displacement, computed in WORLD pixels so it never swims with the camera.
	vec2 p = vec2(wx / ripple_size.x, (row - t * ripple_speed) / ripple_size.y);
	vec2 n = vec2(vnoise(p), vnoise(p + vec2(31.7, 11.3))) * 2.0 - 1.0;
	vec2 offset = n * amplitude * gust * vec2(mix(0.3, 1.0, grow), grow);

	// 2. Splash rings: flattened ellipses that expand and fade.
	float ring = 0.0;
	for (int i = 0; i < splash_count; i++) {
		vec3 s = splash_data[i];
		vec2 d = vec2(wx - s.x, (row - s.y) * 4.0);
		float r = 4.0 + s.z * 30.0;
		float band = 1.0 - step(1.5, abs(length(d) - r));
		ring = max(ring, band * clamp(1.0 - s.z / 1.4, 0.0, 1.0));
	}
	offset.y += ring * 2.0;
	offset = round(offset); // whole pixels only

	// 3. Mirror. Surface is `depth` px above us; sample the same distance above it.
	float surface_y = SCREEN_UV.y - depth * px.y;
	vec2 uv = vec2(SCREEN_UV.x + offset.x * px.x,
				   surface_y - (depth * reflection_stretch - offset.y) * px.y);
	uv.y = min(uv.y, surface_y - 0.5 * px.y); // never sample below the waterline
	vec3 mirrored = texture(screen_tex, uv).rgb;

	// 4. Murky water body mixed with the reflection.
	float k = clamp(depth / fade_depth, 0.0, 1.0);
	vec3 body = mix(water_color, deep_color, k) * ambient;
	float amount = reflectivity * (1.0 - deep_fade * k);
	amount *= smoothstep(0.0, 8.0 * px.y, uv.y); // nothing exists above the screen
	vec3 col = mix(body, mirrored, amount);

	// 5. Light columns: broken vertical streaks under torches and fires.
	for (int i = 0; i < light_count; i++) {
		vec4 l = light_data[i];
		float jitter = round((vnoise(vec2(row / 2.0 - t * 6.0, float(i) * 7.0)) - 0.5) * 8.0 * gust);
		float across = 1.0 - smoothstep(l.w * 0.4, l.w, abs(wx - l.x - jitter));
		float along = exp(-pow((depth - l.y * reflection_stretch) / (14.0 + l.y * 0.4), 2.0));
		float broken = step(0.42, vnoise(vec2(float(i) * 13.0 + wx / 9.0, row / 1.5 - t * 8.0)));
		col += light_tint[i] * l.z * across * along * broken * grow;
	}

	// 6. Glints: short horizontal dashes on some rows.
	float g = vnoise(vec2(wx / 11.0 + t * 1.3 + hash(vec2(row, 3.0)) * 50.0, row * 0.73));
	float glint = step(0.80, g) * step(0.82, hash(vec2(row, 9.0))) * grow * (1.0 - k);
	col = mix(col, edge_color * ambient, glint * glint_amount);
	col = mix(col, edge_color * ambient, ring * 0.55);

	// 7. Waterline: one bright pixel, then one dark one, to seat the bank.
	if (row < 1.0) {
		col = mix(col, edge_color * ambient, 0.6);
	} else if (row < 2.0) {
		col *= 0.75;
	}

	COLOR = vec4(col, 1.0);
}
