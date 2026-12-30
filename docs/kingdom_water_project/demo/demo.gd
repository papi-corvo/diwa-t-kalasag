extends Node2D
## Placeholder art drawn in code. Arrows: move. N: day/night. Space: splash. Up/Down: wind.

const WATERLINE := 176.0

class Scenery extends Node2D:
	func _draw() -> void:
		var rng := RandomNumberGenerator.new()
		rng.seed = 7
		for i in range(-30, 60):  # trees
			var x := i * 34.0 + rng.randf_range(-10, 10)
			var h := rng.randf_range(45, 90)
			draw_rect(Rect2(x, WATERLINE - 30, 5, 22), Color("3a2e2a"))
			draw_colored_polygon(PackedVector2Array([Vector2(x - 17, WATERLINE - 24),
					Vector2(x + 2, WATERLINE - 24 - h), Vector2(x + 21, WATERLINE - 24)]),
					Color("2f5543").darkened(rng.randf() * 0.25))
		draw_rect(Rect2(-1100, WATERLINE - 10, 3200, 10), Color("5b6b3a"))  # bank
		draw_rect(Rect2(-1100, WATERLINE - 3, 3200, 3), Color("3f3128"))
		for x in [120.0, 360.0]:  # towers
			draw_rect(Rect2(x, WATERLINE - 82, 26, 74), Color("8b8378"))
			draw_rect(Rect2(x - 5, WATERLINE - 90, 36, 10), Color("a9473b"))
			draw_rect(Rect2(x + 10, WATERLINE - 62, 6, 9), Color("2b2421"))

class Rider extends Node2D:
	func _draw() -> void:
		draw_rect(Rect2(-13, -22, 26, 11), Color("d9d2c3"))  # horse
		draw_rect(Rect2(9, -31, 7, 12), Color("d9d2c3"))
		for x in [-12, -6, 5, 10]:
			draw_rect(Rect2(x, -11, 3, 11), Color("b7ae9d"))
		draw_rect(Rect2(-4, -34, 9, 13), Color("b03a48"))    # rider
		draw_rect(Rect2(-3, -41, 7, 7), Color("e8b796"))
		draw_rect(Rect2(-3, -44, 7, 3), Color("f2c14e"))     # crown

class Reeds extends Node2D:
	func _draw() -> void:
		var rng := RandomNumberGenerator.new()
		rng.seed = 3
		for i in 46:
			var x := rng.randf_range(-600, 1100)
			for j in 5:
				var h := rng.randf_range(8, 20)
				draw_rect(Rect2(x + j * 2, 232 - h, 1, h + 40), Color("26351f"))

var night := false
var sky := TextureRect.new()
var modulate_node := CanvasModulate.new()
var water := KingdomWater.new()
var rider := Rider.new()
var camera := Camera2D.new()

func _ready() -> void:
	var sky_layer := CanvasLayer.new()
	sky_layer.layer = -10
	var grad := Gradient.new()
	grad.colors = PackedColorArray([Color("5d7fb0"), Color("e8c39e")])
	var sky_tex := GradientTexture2D.new()
	sky_tex.gradient = grad
	sky_tex.fill_to = Vector2(0, 0.65)
	sky.texture = sky_tex
	sky.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	sky.size = Vector2(480, 270)
	sky_layer.add_child(sky)
	add_child(sky_layer)

	add_child(Scenery.new())
	for x in [100.0, 168.0, 340.0, 408.0]:
		_add_torch(Vector2(x, WATERLINE - 26))
	rider.position = Vector2(240, WATERLINE - 8)
	add_child(rider)

	water.position.y = WATERLINE
	water.ambient_source = modulate_node
	add_child(water)          # after the world...
	add_child(Reeds.new())    # ...and before the foreground

	add_child(modulate_node)
	camera.position = Vector2(240, 135)
	add_child(camera)
	set_night(false)

func _add_torch(pos: Vector2) -> void:
	var pole := ColorRect.new()
	pole.position = pos + Vector2(-1, 2)
	pole.size = Vector2(2, 18)
	pole.color = Color("3a2a20")
	add_child(pole)
	var flame := ColorRect.new()
	flame.position = pos + Vector2(-2, -3)
	flame.size = Vector2(4, 5)
	flame.color = Color("ffc45a")
	var unshaded := CanvasItemMaterial.new()
	unshaded.light_mode = CanvasItemMaterial.LIGHT_MODE_UNSHADED
	flame.material = unshaded
	add_child(flame)
	var grad := Gradient.new()
	grad.colors = PackedColorArray([Color.WHITE, Color(1, 1, 1, 0)])
	var tex := GradientTexture2D.new()
	tex.gradient = grad
	tex.fill = GradientTexture2D.FILL_RADIAL
	tex.fill_from = Vector2(0.5, 0.5)
	tex.fill_to = Vector2(1.0, 0.5)
	tex.width = 96
	tex.height = 96
	var light := PointLight2D.new()
	light.texture = tex
	light.position = pos
	light.color = Color("ff9a3c")
	light.add_to_group("water_lights")
	add_child(light)

func set_night(value: bool) -> void:
	night = value
	modulate_node.color = Color("39446e") if night else Color.WHITE
	sky.modulate = modulate_node.color # CanvasModulate skips other CanvasLayers
	for l in get_tree().get_nodes_in_group("water_lights"):
		l.enabled = night

func _process(delta: float) -> void:
	var dir := Input.get_axis("ui_left", "ui_right")
	rider.position.x += dir * 70.0 * delta
	if dir != 0.0:
		rider.scale.x = signf(dir)
	camera.position.x = roundf(rider.position.x)
	water.wind = clampf(water.wind + Input.get_axis("ui_down", "ui_up") * delta, 0.0, 1.0)

func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventKey and event.pressed and not event.echo:
		if event.keycode == KEY_N:
			set_night(not night)
		elif event.keycode == KEY_SPACE:
			water.splash(rider.position.x, 14.0)
