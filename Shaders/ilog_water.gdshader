shader_type canvas_item;

// Pixelated river water in the style of Kingdom's water:
// the scene above the waterline is mirrored into the water, pushed around by
// several rolling wave layers, then tinted, highlighted and topped with foam.
// Everything is rounded to whole world pixels, so the 4x zoom stays pixel art.
//
// The river is seen from the side: the top edge of the shape is the far bank
// (land) and the bottom edge is the near bank (toward the camera). The water
// flows along the river, from the left side of the screen to the right side.
//
// The water shape can be moved, scaled or reshaped freely: every wave, crest,
// sparkle and foam line is based on world coordinates, so the pattern keeps its
// size and shape. `Script/Ilog.cs` keeps `surface_y` on the top edge of the
// drawn shape.

// World-space y of the water surface line (the top edge of the water shape,
// the far bank). Set automatically by Script/Ilog.cs. This value is only the
// start value.
uniform float surface_y = 64.0;
// World depth (in px below the surface) where the water reaches its bottom look:
// longest waves, tallest waves, deepest colour. Rows below this keep the bottom
// look, so a deeper river only adds more water in the same style.
uniform float depth_range = 100.0;
// One drawn pixel block in world pixels (1 = native art pixels).
uniform float pixel_size = 1.0;
uniform float wave_strength = 3.0;
uniform float wave_speed = 1.0;
// Flow: the river runs sideways along the screen, left bank (far) to right bank (near).
// current_speed is how far the water body moves downstream, world px/s (positive = left to right).
// streak_strength is how strongly the surface is stretched into flow lines along the current.
uniform float current_speed = 10.0;
uniform float streak_strength = 0.7;
uniform float reflectivity : hint_range(0.0, 1.0) = 0.62;
uniform float sparkle_strength : hint_range(0.0, 2.0) = 0.9;
uniform vec4 shallow_color : source_color = vec4(0.11, 0.40, 0.48, 1.0);
uniform vec4 deep_color : source_color = vec4(0.03, 0.14, 0.22, 1.0);
uniform vec4 foam_color : source_color = vec4(0.80, 0.95, 0.96, 1.0);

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

float value_noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	float a = hash21(i);
	float b = hash21(i + vec2(1.0, 0.0));
	float c = hash21(i + vec2(0.0, 1.0));
	float d = hash21(i + vec2(1.0, 1.0));
	return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

void fragment() {
	float t = TIME * wave_speed;

	// Snap to the world pixel grid so the whole effect stays pixel art.
	vec2 wp = (floor(world_pos / pixel_size) + 0.5) * pixel_size;
	// Distance below the surface (far bank), in world px.
	float d = max(wp.y - surface_y, 0.0);
	float depth = clamp(d / depth_range, 0.0, 1.0);

	// Faster in the middle of the channel (away from the banks), slower near the banks.
	float middle = sin(clamp(d / max(depth_range, 1.0), 0.0, 1.0) * 3.14159);
	float flow = current_speed * mix(0.55, 1.0, middle);
	// How far the water has moved downstream (world px along +x), wrapped to one wave period.
	float drift = mod(t * flow, 4096.0);

	// Perspective: waves are short and small near the far bank, long and tall near the viewer.
	float persp = mix(0.35, 1.0, depth);
	float amp = wave_strength * mix(0.25, 1.0, depth);

	// Three rolling wave layers, all travelling along +x (left to right), each a bit faster
	// and shorter than the one before. The y term tilts the crests like a river seen sideways.
	float w1 = sin((wp.x - drift * 0.85) * 0.070 / persp + wp.y * 0.060 / persp + t * 0.35);
	float w2 = sin((wp.x - drift * 1.20) * 0.130 / persp - wp.y * 0.045 / persp + 1.3);
	float w3 = sin((wp.x - drift * 1.60) * 0.240 / persp + wp.y * 0.100 / persp + 2.1);

	float dx = (w1 + w2 * 0.55 + w3 * 0.30) * amp;
	float dy = (w2 * 0.35 + w3 * 0.20) * amp;

	// Reflected world point: mirrored around the surface line, shifted by the waves.
	vec2 refl_world = vec2(
		(floor((wp.x + dx) / pixel_size) + 0.5) * pixel_size,
		(floor((2.0 * surface_y - wp.y + dy) / pixel_size) + 0.5) * pixel_size
	);

	// Screen pixels per world pixel, read from the drawing itself. This follows
	// the camera zoom, window size and content scale on its own, so no value
	// needs to be kept in sync with the camera.
	float px_per_world = 1.0 / max(length(dFdx(world_pos)), 0.00001);
	vec2 sample_uv = SCREEN_UV + (refl_world - world_pos) * px_per_world * SCREEN_PIXEL_SIZE;
	vec3 refl = texture(screen_tex, sample_uv).rgb;

	// Water colour, darker with depth.
	vec3 water = mix(shallow_color.rgb, deep_color.rgb, depth);

	// Mix the flipped scene with the water colour.
	float amount = reflectivity * mix(1.0, 0.55, depth);
	vec3 col = mix(water, refl * 0.95, amount);

	// Bright crest lines where the waves pile up (they travel downstream with the water).
	float crest = w1 * 0.55 + w2 * 0.30 + w3 * 0.15;
	float line = smoothstep(0.55, 0.88, crest);
	col = mix(col, foam_color.rgb, line * 0.28);

	// Flow streaks: long thin lines of lighter water stretched along +x (the current).
	// The noise is squashed in y, then moved downstream with the same drift as the waves.
	float rows = floor(d / max(pixel_size, 0.001));
	float streak_noise = value_noise(vec2((wp.x - drift * 1.4) * 0.075, rows * 0.85 + 7.0));
	float streak = smoothstep(0.62, 0.86, streak_noise);
	col = mix(col, foam_color.rgb, streak * streak_strength * mix(0.12, 0.32, depth));

	// Small glints that roll along the crests and drift with the current.
	float spark_noise = value_noise(vec2((wp.x - drift * 1.9) * 0.22 / persp, rows * 0.42 + 3.0));
	float spark = smoothstep(0.82, 0.96, spark_noise) * smoothstep(0.20, 0.70, crest);
	col = mix(col, foam_color.rgb, spark * sparkle_strength * mix(0.35, 0.9, depth));

	// Foam line that breathes along the surface, travelling downstream.
	float foam_h = 1.6 + 1.4 * sin((wp.x - drift) * 0.30 + 1.4) + 0.8 * sin((wp.x - drift * 1.3) * 0.66 + 2.1);
	foam_h += 1.2 * step(0.55, value_noise(vec2(floor((wp.x - drift) / 3.0), floor(t * 2.0))));
	float foam = 1.0 - step(foam_h, d);
	col = mix(col, foam_color.rgb, foam * 0.80);

	COLOR = vec4(col, 1.0);
}
