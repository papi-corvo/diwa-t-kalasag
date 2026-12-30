class_name KingdomWater
extends Node2D
## Put this node AT the waterline (its y position is the surface).
## It must draw after everything it reflects and before anything in front of it.
## Do not rotate or scale it, or its parents.

const SHADER: Shader = preload("res://water/kingdom_water.gdshader")
const MAX_LIGHTS := 16
const MAX_SPLASHES := 8
const SPLASH_LIFE := 1.4

@export var min_depth := 90.0
@export var margin := 32.0
@export var ambient_source: CanvasModulate
@export_range(0.0, 1.0) var wind := 0.3

var material_instance := ShaderMaterial.new()
var _surface := ColorRect.new()
var _splashes: Array[Vector3] = []  # x, depth, age


func _ready() -> void:
	process_priority = 1000  # run after the camera has moved
	material_instance.shader = SHADER
	_surface.material = material_instance
	_surface.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(_surface)


## world_x in global coordinates, depth in pixels below the waterline.
func splash(world_x: float, depth := 6.0) -> void:
	if _splashes.size() >= MAX_SPLASHES:
		_splashes.pop_front()
	_splashes.append(Vector3(world_x, depth, 0.0))


func _process(delta: float) -> void:
	# Cover exactly what the camera sees, however far it travels.
	var view := get_viewport().get_canvas_transform().affine_inverse() * get_viewport_rect()
	_surface.position = Vector2(floorf(view.position.x - margin - global_position.x), 0.0)
	_surface.size = Vector2(ceilf(view.size.x + margin * 2.0),
			maxf(min_depth, view.end.y - global_position.y + margin))

	var ambient := ambient_source.color if ambient_source else Color.WHITE
	material_instance.set_shader_parameter("ambient", ambient)
	material_instance.set_shader_parameter("wind", wind)
	_update_lights(view, 1.0 - ambient.get_luminance())
	_update_splashes(delta)


## Any PointLight2D in the group "water_lights" gets a reflection column.
func _update_lights(view: Rect2, darkness: float) -> void:
	var data := PackedVector4Array()
	var tint := PackedVector3Array()
	for node in get_tree().get_nodes_in_group("water_lights"):
		var light := node as PointLight2D
		if light == null or not light.enabled or not light.is_visible_in_tree():
			continue
		var p := light.global_position
		var height := global_position.y - p.y
		if height < 0.0 or p.x < view.position.x - margin or p.x > view.end.x + margin:
			continue
		data.append(Vector4(p.x, height, light.energy * darkness, 5.0))
		tint.append(Vector3(light.color.r, light.color.g, light.color.b))
		if data.size() == MAX_LIGHTS:
			break
	material_instance.set_shader_parameter("light_count", data.size())
	if not data.is_empty():
		data.resize(MAX_LIGHTS)
		tint.resize(MAX_LIGHTS)
		material_instance.set_shader_parameter("light_data", data)
		material_instance.set_shader_parameter("light_tint", tint)


func _update_splashes(delta: float) -> void:
	for i in range(_splashes.size() - 1, -1, -1):
		_splashes[i].z += delta
		if _splashes[i].z > SPLASH_LIFE:
			_splashes.remove_at(i)
	var data := PackedVector3Array(_splashes)
	material_instance.set_shader_parameter("splash_count", data.size())
	if not data.is_empty():
		data.resize(MAX_SPLASHES)
		material_instance.set_shader_parameter("splash_data", data)
