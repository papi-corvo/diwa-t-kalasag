shader_type canvas_item;

// Pixelated river water in the style of Kingdom's water:
// the scene above the waterline is mirrored into the water, pushed around by
// several rolling wave layers, faded into the water colour, then drawn with
// wave bands, flowing dashes, glints and a foam line on the surface.
// Everything is rounded to whole world pixels, so the camera zoom stays pixel art.
//
// The river is seen from the side: the top edge of the shape is the far bank
// (land) and the bottom edge is the near bank (toward the camera). The water
// flows along the river, from the left side of the screen to the right side.
//
// The water shape can be moved, scaled or reshaped freely: every wave, crest,
// dash, sparkle and foam line is based on world coordinates, so the pattern keeps
// its size and shape. `Script/Ilog.cs` keeps `surface_y` on the top edge of the
// drawn shape.
//
// Day and night (Script/DayNightCycle.cs): the engine's CanvasModulate tints this
// node's output like every other world object, so the water colours below are not
// tinted here. The reflection is sampled from the screen, which already carries
// the tint, and the engine tints the output once more, so that sample is divided
// by `ambient_tint` to keep it at land x tint.

// World-space y of the water surface line (the top edge of the water shape,
// the far bank). Set automatically by Script/Ilog.cs. This value is only the
// start value.
uniform float surface_y = 64.0;
// Running water time in seconds, set every frame by Script/Ilog.cs. The water
// keeps its own clock, so it never jumps like the engine TIME uniform can at
// the hourly rollover. This value is only the start value.
uniform float flow_time = 0.0;
// World depth (in px below the surface) where the water reaches its bottom look:
// longest waves, deepest colour. Rows below this keep the bottom look, so a
// deeper river only adds more water in the same style.
uniform float depth_range : hint_range(1.0, 128.0) = 44.0;
// World depth (in px below the surface) where the bank reflection has faded out.
// The bank mirrors right under the edge, then the water colour takes over.
uniform float reflection_depth : hint_range(1.0, 128.0) = 48.0;
// One drawn pixel block in world pixels (1 = native art pixels).
uniform float pixel_size : hint_range(1.0, 8.0) = 1.0;
uniform float wave_strength : hint_range(0.0, 4.0) = 1.8;
uniform float wave_speed : hint_range(0.0, 3.0) = 0.8;
// Flow: the river runs sideways along the screen, left bank (far) to right bank (near).
// current_speed is how far the water body moves downstream, world px/s (positive = left to right).
// streak_strength is how strongly the flow dashes show on the surface.
uniform float current_speed : hint_range(-32.0, 32.0) = 8.0;
uniform float streak_strength : hint_range(0.0, 1.0) = 0.45;
uniform float reflectivity : hint_range(0.0, 1.0) = 0.82;
uniform float sparkle_strength : hint_range(0.0, 2.0) = 0.5;
uniform vec4 shallow_color : source_color = vec4(0.18, 0.47, 0.43, 1.0);
uniform vec4 deep_color : source_color = vec4(0.05, 0.21, 0.21, 1.0);
uniform vec4 foam_color : source_color = vec4(0.80, 0.95, 0.96, 1.0);
// Day/night colour (white = full day), set by Script/DayNightCycle.cs. Raw
// multiplier, no source_color, so it matches the sRGB numbers of the screen.
uniform vec4 ambient_tint = vec4(1.0, 1.0, 1.0, 1.0);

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
	float t = flow_time * wave_speed;

	// Guard pixel_size once, then snap to the world pixel grid so the whole
	// effect stays pixel art.
	float px = max(pixel_size, 0.001);
	vec2 wp = (floor(world_pos / px) + 0.5) * px;
	// Distance below the surface (far bank), in world px.
	float d = max(wp.y - surface_y, 0.0);
	float depth = clamp(d / depth_range, 0.0, 1.0);

	// How far the water has moved downstream (world px along +x). The waves and
	// the surface detail use the same current, so nothing shears sideways.
	float drift = t * current_speed;

	// Perspective: ripples are short and small near the far bank, long and tall near the viewer.
	float persp = mix(0.45, 1.0, depth);
	float amp = wave_strength * mix(0.30, 1.0, depth);

	// Three rolling wave layers, all downstream (+x) at the current speed x 0.95,
	// 1.20 and 1.45. Each phase depends on (x - speed * t) only: every layer is a
	// rigid downstream slide, so fronts never shear and the beats run downstream too.
	// The -y term tilts all crests with the current: lower rows sit further right.
	float w1 = sin((wp.x - drift * 0.95) * 0.075 / persp - wp.y * 0.022 / persp);
	float w2 = sin((wp.x - drift * 1.20) * 0.145 / persp - wp.y * 0.014 / persp + 1.3);
	float w3 = sin((wp.x - drift * 1.45) * 0.250 / persp - wp.y * 0.028 / persp + 2.1);

	float dx = (w1 + w2 * 0.35 + w3 * 0.15) * amp;
	float dy = (w2 * 0.28 + w3 * 0.12) * amp;

	// Reflected world point: mirrored around the surface line, shifted by the waves.
	vec2 refl_world = vec2(
		(floor((wp.x + dx) / px) + 0.5) * px,
		(floor((2.0 * surface_y - wp.y + dy) / px) + 0.5) * px
	);

	// Convert the reflected world point to screen UV with the actual x and y
	// screen-to-world steps. The river node is stretched much more on x than y,
	// so one shared scale factor sends samples far outside the screen.
	vec2 world_step_x = dFdx(world_pos);
	vec2 world_step_y = dFdy(world_pos);
	float determinant = world_step_x.x * world_step_y.y - world_step_x.y * world_step_y.x;
	determinant = abs(determinant) < 1e-8 ? 1e-8 : determinant;   // guard a collapsed polygon
	vec2 world_delta = refl_world - world_pos;
	vec2 screen_pixel_delta = vec2(
		(world_delta.x * world_step_y.y - world_delta.y * world_step_y.x) / determinant,
		(world_step_x.x * world_delta.y - world_step_x.y * world_delta.x) / determinant
	);
	vec2 sample_uv = SCREEN_UV + screen_pixel_delta * SCREEN_PIXEL_SIZE;
	// Undo the day/night tint the screen already carries (the engine tints this
	// node's output once more, which gives land x tint).
	vec3 refl = texture(screen_tex, sample_uv).rgb / max(ambient_tint.rgb, vec3(0.001));

	// Water colour, darker with depth (fast at first, so the deep teal shows early).
	vec3 water = mix(shallow_color.rgb, deep_color.rgb, sqrt(depth));

	// Reflection: the bank mirrors right below the edge, only lightly tinted toward
	// the water colour, and fades out within reflection_depth world px.
	vec3 refl_tinted = mix(refl, water, 0.08 + 0.10 * depth);
	float refl_fade = exp(-d / max(reflection_depth, 0.001));
	float amount = reflectivity * refl_fade;
	vec3 col = mix(water, refl_tinted, amount);

	// Wave bands: a soft light band on each crest with a faint darker trough just
	// ahead of it, so the swell reads as rounded water. Both travel downstream.
	float crest = w1 * 0.55 + w2 * 0.30 + w3 * 0.15;
	float line = smoothstep(0.55, 0.90, crest);
	float trough = smoothstep(0.45, 0.85, -crest);
	col = mix(col, mix(shallow_color.rgb, foam_color.rgb, 0.40), line * 0.12);
	col = mix(col, deep_color.rgb, trough * 0.10);

	// Flow dashes: short light lines on single world-pixel rows that slide
	// downstream. Each row has its own seed, length and speed, so the surface
	// reads as moving water. They stay flat: every row moves along +x only.
	float lane = floor(d / px);
	float lane_seed = hash21(vec2(lane, 7.31));
	float has_dash = step(0.74, fract(lane_seed * 5.13));
	float dash_speed = current_speed * mix(1.25, 1.75, fract(lane_seed * 9.71));
	float dash_len = mix(6.0, 14.0, fract(lane_seed * 3.37)) * mix(0.85, 1.25, depth);
	float dash_x = (wp.x - t * dash_speed) / dash_len + lane_seed * 31.0;
	float dash_cell = floor(dash_x);
	float dash_f = fract(dash_x);
	float dash_on = step(0.80, hash21(vec2(dash_cell, lane + 2.0)));
	float dash_gain = mix(0.55, 1.0, hash21(vec2(dash_cell, lane + 11.0))); // each dash has its own brightness
	float dash_env = smoothstep(0.0, 0.35, dash_f) * (1.0 - smoothstep(0.65, 1.0, dash_f));
	float dash = has_dash * dash_on * dash_env * smoothstep(1.5, 4.0, d);
	vec3 dash_col = mix(foam_color.rgb, shallow_color.rgb, 0.45);
	col = mix(col, dash_col, dash * dash_gain * streak_strength * mix(0.20, 0.40, depth));

	// Small glints that twinkle on the wave crests and drift with the current.
	float spark_noise = value_noise(vec2((wp.x - drift * 1.35) * 0.24 / persp, lane * 0.45 + 3.0));
	float spark = smoothstep(0.88, 0.97, spark_noise) * smoothstep(0.30, 0.70, crest);
	col = mix(col, foam_color.rgb, spark * sparkle_strength * mix(0.40, 0.75, depth));

	// Foam line that breathes along the surface, travelling downstream.
	float foam_h = 1.5 + 0.9 * sin((wp.x - drift) * 0.24 + 1.4) + 0.5 * sin((wp.x - drift * 1.25) * 0.58 + 2.1);
	foam_h += 1.1 * step(0.55, value_noise(vec2((wp.x - drift) * 0.12, floor(t * 2.5))));
	float foam = 1.0 - step(foam_h, d);
	col = mix(col, foam_color.rgb, foam * 0.82);

	COLOR = vec4(col, 1.0);
}
