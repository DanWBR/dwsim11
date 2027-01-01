class_name PlantGrid
extends Node3D
## The grid on the ground of the plant, with its coordinates. The lines lie on whole multiples of the step in the
## plant's frame (x east, y north, the same numbers as the measure and the layout panel), so a line reads as a
## coordinate. The step follows the size of the view: 5 m close up, then 10, 20, 50 and 100 m, and a 1 m subgrid
## shows when the view is small. The coordinates stand along the south and the west edges of the grid when the whole
## grid is in view, and along a row and a column near the middle of the view when it is closer, one on each major
## line; they keep their size on the screen. The grid shows in edit mode, and the G key shows or hides it whatever
## the mode.

const MAJOR := Color(0.2, 0.24, 0.3, 0.75)
const MINOR := Color(0.35, 0.38, 0.42, 0.35)
const INK := Color(0.13, 0.17, 0.23)

var main: Node3D
## Shown by the G key.
var shown_by_user := false
## Shown because the layout is being edited.
var shown_for_edit := false

var _major: MeshInstance3D
var _minor: MeshInstance3D
var _labels: Node3D
var _box := AABB()
var _step := 0.0
var _fine := false
var _h := 0.0
var _extent := Rect2()
## The middle of the view when the coordinates were last placed (plant's frame), m.
var _anchor := Vector2(INF, INF)


func _init(owner_main: Node3D) -> void:
	main = owner_main


func _ready() -> void:
	_major = _lines_node(MAJOR, 1)
	_minor = _lines_node(MINOR, 0)
	_labels = Node3D.new()
	_labels.name = "grid_labels"
	add_child(_labels)
	visible = false


func _lines_node(c: Color, priority: int) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.albedo_color = c
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.render_priority = priority
	mi.material_override = m
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mi)
	return mi


func toggle_user() -> void:
	shown_by_user = not shown_by_user
	_update_visible()


func set_edit(on: bool) -> void:
	shown_for_edit = on
	_update_visible()


func _update_visible() -> void:
	visible = shown_by_user or shown_for_edit
	if visible:
		_rebuild()


## Fits the grid to the bounds of the plant (Godot frame), with a margin around them.
func fit(box: AABB) -> void:
	_box = box
	_step = 0.0
	if visible:
		_rebuild()


## The step of the major lines for the height of the view (the camera is orthographic), m: about eight lines up the
## view, on 5, 10, 20, 50 or 100 m.
static func step_for(view: float) -> float:
	var want := view / 8.0
	for s in [5.0, 10.0, 20.0, 50.0, 100.0]:
		if want <= s * 1.2:
			return s
	return 100.0


func _process(_delta: float) -> void:
	if not visible or main == null or main.get("rig") == null:
		return
	var d: float = main.rig.view_size
	if step_for(d) != _step or (d < 30.0) != _fine:
		_rebuild()
		return
	var tgt: Vector3 = main.rig.target
	if Vector2(tgt.x, -tgt.z).distance_to(_anchor) > _step * 0.5:
		_place_labels(d, Vector2(tgt.x, -tgt.z))


func _rebuild() -> void:
	if _box.size == Vector3.ZERO:
		return
	var d: float = main.rig.view_size if main != null and main.get("rig") != null else 40.0
	_step = step_for(d)
	_fine = d < 30.0
	# the extent in the plant's frame (x east is Godot x, y north is -Godot z), a step beyond the plant
	var x0 := floorf(_box.position.x / _step) * _step - _step
	var x1 := ceilf(_box.end.x / _step) * _step + _step
	var y0 := floorf(-_box.end.z / _step) * _step - _step
	var y1 := ceilf(-_box.position.z / _step) * _step + _step
	# just over the paving of the site and of the process areas, which lie on the ground level
	var h := maxf(_box.position.y, 0.0) + 0.35
	_major.mesh = _grid_mesh(x0, x1, y0, y1, _step, h, 0.0)
	_minor.mesh = _grid_mesh(x0, x1, y0, y1, 1.0, h - 0.001, _step) if _fine else null
	_h = h
	_extent = Rect2(x0, y0, x1 - x0, y1 - y0)
	var tgt: Vector3 = main.rig.target if main != null and main.get("rig") != null else _box.get_center()
	_place_labels(d, Vector2(tgt.x, -tgt.z))


## The coordinates: along the south and the west edges when the whole grid is in view, otherwise along a row and a
## column a little south and west of the middle of the view, over the major lines within a view of it.
func _place_labels(view: float, middle: Vector2) -> void:
	_anchor = middle
	for c in _labels.get_children():
		c.queue_free()
	var x0 := _extent.position.x
	var y0 := _extent.position.y
	var x1 := _extent.end.x
	var y1 := _extent.end.y
	var row := y0
	var col := x0
	var lo := Vector2(x0 + _step, y0 + _step)
	var hi := Vector2(x1 - _step, y1 - _step)
	if maxf(_extent.size.x, _extent.size.y) > view * 1.4:
		row = clampf(floorf((middle.y - view * 0.3) / _step) * _step, y0, y1)
		col = clampf(floorf((middle.x - view * 0.45) / _step) * _step, x0, x1)
		lo = Vector2(maxf(lo.x, floorf((middle.x - view) / _step) * _step), maxf(lo.y, floorf((middle.y - view) / _step) * _step))
		hi = Vector2(minf(hi.x, ceilf((middle.x + view) / _step) * _step), minf(hi.y, ceilf((middle.y + view) / _step) * _step))
	var x := lo.x
	while x <= hi.x + 0.001:
		# where the row meets the column, the y coordinate stands alone
		if absf(x - col) > 0.001:
			_label(tr("x %s m") % _num(x), Vector3(x, _h, -row))
		x += _step
	var y := lo.y
	while y <= hi.y + 0.001:
		_label(tr("y %s m") % _num(y), Vector3(col, _h, -y))
		y += _step


static func _num(v: float) -> String:
	return String.num(v, 0) if absf(v - roundf(v)) < 0.001 else String.num(v, 1)


## The lines of a grid between x0..x1 and y0..y1 (plant's frame), every step, leaving out the lines that fall on
## a multiple of skip (the major lines drawn by the other mesh).
func _grid_mesh(x0: float, x1: float, y0: float, y1: float, step: float, h: float, skip: float) -> ImmediateMesh:
	var im := ImmediateMesh.new()
	im.surface_begin(Mesh.PRIMITIVE_LINES)
	var k := x0
	while k <= x1 + 0.001:
		if skip <= 0.0 or absf(fposmod(k + skip * 0.5, skip) - skip * 0.5) > 0.001:
			im.surface_add_vertex(Vector3(k, h, -y0))
			im.surface_add_vertex(Vector3(k, h, -y1))
		k += step
	k = y0
	while k <= y1 + 0.001:
		if skip <= 0.0 or absf(fposmod(k + skip * 0.5, skip) - skip * 0.5) > 0.001:
			im.surface_add_vertex(Vector3(x0, h, -k))
			im.surface_add_vertex(Vector3(x1, h, -k))
		k += step
	im.surface_end()
	return im


func _label(text: String, p: Vector3) -> void:
	var l := Label3D.new()
	l.text = text
	l.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	l.fixed_size = true
	l.pixel_size = 0.0011
	l.font_size = 32
	l.outline_size = 10
	l.modulate = INK
	l.outline_modulate = Color(1, 1, 1, 0.85)
	l.no_depth_test = true
	l.render_priority = 2
	l.position = p
	if main != null and main.get("_label_font") != null:
		l.font = main._label_font
	_labels.add_child(l)
