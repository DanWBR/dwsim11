## The physical effect of a release that a process safety study sends ("hazard"): the flame of a
## jet fire (a frustum bent by the wind) or of a pool fire (a tilted cylinder over its pool), a
## fireball that grows, rises and fades, the cloud of a release along the wind (a puff moves down
## it), a blast that spreads to its outer ring, the jet of the leak, and the outlines and rings of
## the effect levels on the ground with their labels; and a flare stack at its real size with the
## radiation field of its flame (bands over the ground and on a vertical section, curves, labels and a
## legend). Lengths come in mm in the DWSIM frame; a new
## message replaces the effect, and one without items clears it.
extends Node3D

const _LabelBox = preload("res://scripts/label_box.gd")
const MM := 0.001

var main: Node3D
var title := ""
## What is drawn, for the self-test and the captures: "flame", "pool", "cloud"...
var kinds: Array = []
var _anim: Array = []
var _bounds := PackedVector3Array()
var _flame_shader: Shader
## The water of a jet: stripes that run along the path, and the part of the path the jet has reached so far.
var _jet_shader: Shader
## The looping sounds of the effect (a fire, the jets, the sprays), which follow the playback and the user's volume.
var _loops: Array = []
## The cycle of the message being drawn, s, which the jets that run out start again with.
var _msg_cycle := 0.0
static var _snd := {}
var _shimmer_shader: Shader
var _t0 := 0.0
## The seconds since the effect was drawn, summed frame by frame (so that a recording at a fixed frame rate follows it).
var _clock := 0.0
## The item of the message the user can drag (a flare stack): its id, its base (Godot frame) and its parts.
var _movable_id := ""
var _movable_base := Vector3.ZERO
var _movable_parts: Array = []
var _dragging := false
var _drag_anchor := Vector3.ZERO
var _drag_offset := Vector3.ZERO
var _press_screen := Vector2.ZERO
## The last "hazard.move" the window sent (for the self-test).
var last_move: Dictionary = {}


func _init(owner_main: Node3D) -> void:
	main = owner_main


func _ready() -> void:
	_flame_shader = Shader.new()
	_flame_shader.code = """
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never;
uniform float seed = 0.0;
uniform float fade = 1.0;
void fragment() {
	float flick = 0.82 + 0.18 * sin(TIME * 11.0 + UV.x * 25.0 + seed) * sin(TIME * 6.3 + UV.y * 11.0);
	vec3 hot = vec3(1.6, 0.95, 0.3);
	vec3 cool = vec3(1.1, 0.28, 0.04);
	float edge = clamp(abs(dot(NORMAL, VIEW)), 0.0, 1.0);
	ALBEDO = mix(hot, cool, UV.y) * flick;
	ALPHA = clamp(0.2 + 0.8 * edge * edge, 0.0, 1.0) * 0.55 * fade;
}
"""
	# the heat shimmer over a flame: the picture behind it wavers, more near the flame, upright toward the camera
	_shimmer_shader = Shader.new()
	_shimmer_shader.code = """
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
uniform sampler2D screen : hint_screen_texture, filter_linear_mipmap;
uniform float strength = 0.006;
void vertex() {
	vec3 side = normalize(vec3(INV_VIEW_MATRIX[0].x, 0.0, INV_VIEW_MATRIX[0].z));
	vec3 up = vec3(0.0, 1.0, 0.0);
	vec3 centre = MODEL_MATRIX[3].xyz;
	vec3 world = centre + side * VERTEX.x * length(MODEL_MATRIX[0].xyz) + up * VERTEX.y * length(MODEL_MATRIX[1].xyz);
	POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(world, 1.0);
}
void fragment() {
	float edge = smoothstep(0.0, 0.25, UV.x) * smoothstep(1.0, 0.75, UV.x) * smoothstep(0.0, 0.15, 1.0 - UV.y) * smoothstep(1.0, 0.6, 1.0 - UV.y);
	vec2 off = vec2(sin(UV.y * 31.0 - TIME * 7.0 + UV.x * 9.0), cos(UV.y * 23.0 - TIME * 5.3 + UV.x * 4.0)) * strength * edge;
	ALBEDO = textureLod(screen, SCREEN_UV + off, 0.0).rgb;
	ALPHA = edge;
}
"""


## The legend of the colours, which the window places at its left side (main._process).
var legend_panel: Control
## The kind of item the user is placing with a click on the ground ("" when not placing), the hint the legend shows
## meanwhile, and the last "hazard.add" the window sent (for the self-test).
var adding := ""
var add_hint := ""
## The kinds of the legend go on the surfaces of the plant (release points), not on the ground.
var add_surface := false
var last_add := {}
var _add_status: Label

## The playback of an animated effect, as a video player has it: the bar at the bottom of the window, whether it plays,
## the speed, whether it starts again at the end, and the length of one run of the animation, s (0 without one).
var play_bar: PanelContainer
var playing := true
var speed := 1.0
var loop := true
var _period := 0.0
var _play_button: Button
var _time_slider: HSlider
var _time_label: Label
var _loop_check: CheckBox
var _setting_slider := false
const SPEEDS := [0.25, 0.5, 1.0, 2.0, 4.0]


func clear() -> void:
	for c in get_children():
		c.queue_free()
	legend_panel = null
	add_surface = false
	_period = 0.0
	_surfaces.clear()
	_view_nodes.clear()
	_legend_views.clear()
	_view_buttons.clear()
	surface_view = 0
	if play_bar != null:
		play_bar.visible = false
	_anim.clear()
	kinds.clear()
	_bounds.clear()
	_loops.clear()
	title = ""
	_movable_id = ""
	_movable_parts.clear()
	_dragging = false
	_detectors.clear()
	_drag_id = ""
	adding = ""
	_add_status = null
	position = Vector3.ZERO


## Draws the effect of a hazard message.
func show_effect(m: Dictionary) -> void:
	clear()
	var items: Array = m.get("items", [])
	if items.is_empty():
		return
	title = str(m.get("title", ""))
	_msg_cycle = float(m.get("cycle", 0.0))
	_t0 = Time.get_ticks_msec() / 1000.0
	_clock = 0.0
	var k := 0
	for it in items:
		if not (it is Dictionary):
			continue
		k += 1
		var first := get_child_count()
		match str(it.get("kind", "")):
			"flame":
				_flame(it, k)
			"pool":
				_pool(it)
			"fireball":
				_fireball(it, k)
			"cloud":
				_cloud(it)
			"mesh":
				_mesh(it)
			"surface":
				_surface(it)
			"contour":
				_outline(_ground_points(it.get("points", [])), _color(it, "#e8590c"), str(it.get("text", "")))
			"route":
				_outline(_ground_points(it.get("points", [])), _color(it, "#2b8a3e"), str(it.get("text", "")), false)
			"ring":
				_ring(it)
			"blast":
				_blast(it)
			"spray":
				_spray(it)
			"zone":
				_zone(it)
			"building":
				_building(it)
			"stack":
				_stack(it)
			"flare":
				_flare_flame(it)
			"heatmap":
				_heatmap(it)
			"section":
				_section(it)
			"polyline":
				_polyline(it)
			"label":
				_text_item(it)
			"detector":
				_detector(it)
			"waterjet":
				_waterjet(it)
			"watercone":
				_watercone(it)
		# an item of one view (a label of the wall temperature) goes under the node of that view, which the switch of the
		# legend shows or hides
		if it.has("view"):
			var key := int(it["view"])
			if not _view_nodes.has(key):
				var h := Node3D.new()
				h.name = "view_%d" % key
				h.visible = key == 0
				add_child(h)
				_view_nodes[key] = h
			var holder: Node3D = _view_nodes[key]
			var made: Array = []
			for i in range(first, get_child_count()):
				if get_child(i) != holder:
					made.append(get_child(i))
			for c in made:
				c.reparent(holder)
			first = get_child_count()
			# the delay below applies to the nodes it moved
			var delay_v := float(it.get("delay", 0.0))
			if delay_v > 0.0 and not made.is_empty():
				_anim.append({"node": self, "kind": "delay", "nodes": made, "delay": delay_v, "cycle": float(m.get("cycle", 0.0))})
			kinds.append(str(it.get("kind", "")))
			continue
		# an item with a delay shows that many seconds after the effect starts (the sequence of an escalation), and the
		# whole sequence starts again after the message's cycle
		var delay := float(it.get("delay", 0.0))
		if delay > 0.0:
			var nodes: Array = []
			for i in range(first, get_child_count()):
				nodes.append(get_child(i))
			_anim.append({"node": self, "kind": "delay", "nodes": nodes, "delay": delay, "cycle": float(m.get("cycle", 0.0))})
		kinds.append(str(it.get("kind", "")))
	var lg = m.get("legend")
	if lg is Dictionary:
		_legend(lg)
	# the view of the surfaces the message starts with (0 the heat flux, 1 the wall temperature)
	if int(m.get("surface_view", 0)) != 0:
		set_surface_view(int(m.get("surface_view", 0)))
	_period = _animation_length(float(m.get("cycle", 0.0)))
	if _period > 0.0:
		_show_play_bar()
	if title != "":
		# the title over the tallest part of the effect
		var at := SceneBuilder.vec(m.get("at", [0, 0, 0]))
		var top := at.y + 8.0
		var box := AABB(at, Vector3.ZERO)
		for p in _bounds:
			top = maxf(top, p.y + 6.0)
			box = box.expand(p)
		var mid := box.get_center()
		_label(title, Vector3(mid.x, top, mid.z), Color(0.15, 0.15, 0.18), 40)
		_keep(Vector3(mid.x, top + 4.0, mid.z))


## The points the effect reaches, for the view that frames it.
func bounds() -> PackedVector3Array:
	return _bounds


static func _color(it: Dictionary, fallback: String) -> Color:
	return Color.from_string(str(it.get("color", fallback)), Color.from_string(fallback, Color.ORANGE))


func _keep(p: Vector3) -> void:
	_bounds.append(p)


func _ground_points(pts) -> PackedVector3Array:
	var out := PackedVector3Array()
	for p in pts:
		if p is Array and p.size() >= 2:
			out.append(SceneBuilder.g(Vector3(float(p[0]), float(p[1]), 0.0) * MM) + Vector3(0, 0.08, 0))
	return out


# --- flames ------------------------------------------------------------------------------------

func _flame_material(seed: float) -> ShaderMaterial:
	var mat := ShaderMaterial.new()
	mat.shader = _flame_shader
	mat.set_shader_parameter("seed", seed)
	return mat


## The flame of a jet fire (a frustum from r1 to r2 along its axis) or of a pool fire (a tilted
## cylinder over the pool): particles that fly along the axis, a hot core, the smoke at the end (thin
## for a jet, black and heavy for a pool of liquid) and the light of the flame.
func _flame(it: Dictionary, _k: int) -> void:
	var a := SceneBuilder.vec(it.get("a", [0, 0, 0]))
	var b := SceneBuilder.vec(it.get("b", [0, 0, 1000]))
	var axis := b - a
	var length := axis.length()
	if length < 0.05:
		return
	var jet := str(it.get("shape", "")) == "frustum"
	var r1: float
	var r2: float
	if jet:
		r1 = maxf(float(it.get("r1", 0)) * MM, 0.05)
		r2 = maxf(float(it.get("r2", 0)) * MM, r1)
	else:
		r1 = maxf(float(it.get("r", 0)) * MM, 0.1)
		r2 = r1
	var run := Vector3(axis.x, 0, axis.z)
	var rise := axis.y
	var body := _ramp([
		[0.0, Color(1.0, 0.7, 0.2, 0.0)],
		[0.05, Color(1.0, 0.68, 0.16, 0.8)],
		[0.3, Color(1.0, 0.42, 0.04, 0.75)],
		[0.62, Color(0.82, 0.16, 0.02, 0.55)],
		[1.0, Color(0.3, 0.07, 0.03, 0.0)]], false)
	var core := _ramp([
		[0.0, Color(2.2, 1.7, 0.8, 0.0)],
		[0.08, Color(2.0, 1.5, 0.6, 0.7)],
		[0.5, Color(1.6, 0.8, 0.2, 0.45)],
		[1.0, Color(0.8, 0.25, 0.05, 0.0)]], true)
	var smoke: GradientTexture1D
	var drift := run.normalized() * length if run.length() > 0.05 else Vector3(length * 0.3, 0, 0)
	if jet:
		# the jet widens from r1 to r2 along its length
		var size := 2.0 * r2
		var ratio := clampf(r1 / r2, 0.15, 1.0)
		add_child(_flame_layer(a, run, rise, 1.0, 0.85, size, clampi(int(length * 14.0), 80, 500), body,
			_curve([[0.0, ratio], [0.5, 1.0], [1.0, 0.8]]), false, 3.0, true))
		add_child(_flame_layer(a, run * 0.6, rise * 0.6, 0.7, 0.9, size * 0.55, clampi(int(length * 6.0), 40, 200), core,
			_curve([[0.0, ratio], [0.5, 1.0], [1.0, 0.5]]), true, 2.0, true))
		smoke = _ramp([
			[0.0, Color(0.32, 0.31, 0.3, 0.0)],
			[0.15, Color(0.32, 0.31, 0.3, 0.3)],
			[1.0, Color(0.55, 0.55, 0.56, 0.0)]], false)
		add_child(_flame_layer(b, drift * 0.6, length * 0.5, 6.0, 1.0, size * 1.3, 50, smoke,
			_curve([[0.0, 0.5], [1.0, 2.2]]), false, 20.0))
	else:
		# a pool fire burns over the whole pool and narrows toward its top
		var size := clampf(1.2 * r1, 0.8, 0.45 * length + r1)
		add_child(_flame_layer(a, run, rise, 1.3, 0.85, size, clampi(int(length * r1 * 6.0), 120, 700), body,
			_curve([[0.0, 0.7], [0.35, 1.0], [1.0, 0.45]]), false, 4.0, true, r1 * 0.85))
		add_child(_flame_layer(a, run * 0.5, rise * 0.5, 0.8, 0.9, size * 0.6, clampi(int(length * r1 * 2.0), 40, 220), core,
			_curve([[0.0, 0.8], [0.5, 1.0], [1.0, 0.4]]), true, 4.0, true, r1 * 0.6))
		smoke = _ramp([
			[0.0, Color(0.07, 0.07, 0.08, 0.0)],
			[0.12, Color(0.07, 0.07, 0.08, 0.6)],
			[1.0, Color(0.25, 0.25, 0.27, 0.0)]], false)
		add_child(_flame_layer(b - axis * 0.1, drift * 0.8, length * 0.9, 7.0, 1.0, maxf(1.6 * r1, 1.5), clampi(int(r1 * 20.0), 50, 160), smoke,
			_curve([[0.0, 0.6], [1.0, 2.5]]), false, 15.0))
	_shimmer(b, 2.4 * (r2 if jet else r1) + 1.0, 0.7 * length + 2.0)
	var light := OmniLight3D.new()
	light.position = a + axis * 0.4
	light.light_color = Color(1.0, 0.55, 0.2)
	light.light_energy = clampf(length / 6.0, 2.0, 16.0)
	light.omni_range = length * 2.2
	add_child(light)
	_anim.append({"node": light, "kind": "glow", "energy": light.light_energy})
	# the roar of the fire, a jet fire higher and louder
	_loop_sound("jetfire" if jet else "fire", a, 3.0 if jet else 1.0, clampf(length * 0.6, 8.0, 30.0))
	_keep(a)
	_keep(b)
	kinds.append("flame")


## A quad of heat shimmer standing over a point, as wide and as high as given, m (always upright, facing the camera).
func _shimmer(base: Vector3, width: float, height: float) -> void:
	var quad := QuadMesh.new()
	quad.size = Vector2(1.0, 1.0)
	var mat := ShaderMaterial.new()
	mat.shader = _shimmer_shader
	quad.material = mat
	var mi := MeshInstance3D.new()
	mi.mesh = quad
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	mi.scale = Vector3(width, height, 1.0)
	mi.position = base + Vector3(0, height * 0.45, 0)
	add_child(mi)


func _pool(it: Dictionary) -> void:
	var at := SceneBuilder.vec(it.get("at", [0, 0, 0]))
	var d := float(it.get("d", 0)) * MM
	if d <= 0.0:
		return
	var mesh := CylinderMesh.new()
	mesh.top_radius = d / 2.0
	mesh.bottom_radius = d / 2.0
	mesh.height = 0.04
	mesh.radial_segments = 48
	var mat := StandardMaterial3D.new()
	mat.albedo_color = Color(0.05, 0.05, 0.06)
	mat.metallic = 0.4
	mat.roughness = 0.08
	var mi := MeshInstance3D.new()
	mi.mesh = mesh
	mi.material_override = mat
	mi.position = Vector3(at.x, 0.03, at.z)
	add_child(mi)
	_keep(at + Vector3(d / 2, 0, d / 2))
	_keep(at - Vector3(d / 2, 0, d / 2))


func _fireball(it: Dictionary, k: int) -> void:
	var at := SceneBuilder.vec(it.get("at", [0, 0, 0]))
	var r := float(it.get("d", 0)) * MM / 2.0
	var mesh := SphereMesh.new()
	mesh.radius = r
	mesh.height = 2.0 * r
	var mi := MeshInstance3D.new()
	mi.mesh = mesh
	# "see_through": a faint ball, so that the plant under a large fireball and its heated surfaces show
	var faint := bool(it.get("see_through", false))
	if faint:
		var m := StandardMaterial3D.new()
		m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		m.cull_mode = BaseMaterial3D.CULL_DISABLED
		m.depth_draw_mode = BaseMaterial3D.DEPTH_DRAW_DISABLED
		m.albedo_color = Color(1.0, 0.55, 0.15, 0.12)
		mi.material_override = m
	else:
		mi.material_override = _flame_material(float(k) * 2.3)
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	mi.position = at
	add_child(mi)
	_anim.append({"node": mi, "kind": "fireball", "at": at, "t": maxf(1.0, float(it.get("t", 5)))})
	_loop_sound("fire", at, 4.0, 40.0, mi)
	var light := OmniLight3D.new()
	light.position = at
	light.light_color = Color(1.0, 0.6, 0.25)
	light.light_energy = 4.0 if faint else 16.0
	light.omni_range = r * 6.0
	add_child(light)
	# "frame": false leaves the ball out of the view that frames the effect (the plant fills the view)
	if bool(it.get("frame", true)):
		_keep(at + Vector3(r, r, r))
		_keep(at - Vector3(r, at.y, r))


# --- clouds ------------------------------------------------------------------------------------

## A surface given as triangles (an isosurface of a run in another program, such as DisperSim 3D): "vertices" as a flat
## list of x, y, z in mm in the DWSIM frame, "triangles" as a flat list of their indices, drawn see-through.
func _mesh(it: Dictionary) -> void:
	var v: Array = it.get("vertices", [])
	var t: Array = it.get("triangles", [])
	if v.size() < 9 or t.size() < 3:
		return
	var c := _color(it, "#f2c94c")
	var verts := PackedVector3Array()
	for i in int(v.size() / 3):
		var p := SceneBuilder.g(Vector3(float(v[3 * i]), float(v[3 * i + 1]), float(v[3 * i + 2])) * MM)
		verts.append(p)
		_keep(p)
	var idx := PackedInt32Array()
	for i in t:
		idx.append(int(i))
	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = verts
	arrays[Mesh.ARRAY_INDEX] = idx
	var am := ArrayMesh.new()
	am.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
	var mat := StandardMaterial3D.new()
	var alpha := float(it.get("alpha", 0.35))
	if bool(it.get("shaded", false)):
		# a solid body (the fireproofing over a support): lit like the plant, opaque unless alpha says otherwise
		var st := SurfaceTool.new()
		st.create_from_arrays(arrays, Mesh.PRIMITIVE_TRIANGLES)
		st.generate_normals()
		am = st.commit()
		mat.shading_mode = BaseMaterial3D.SHADING_MODE_PER_PIXEL
		mat.roughness = 0.9
		mat.cull_mode = BaseMaterial3D.CULL_DISABLED
		if alpha < 1.0:
			mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	else:
		mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		mat.cull_mode = BaseMaterial3D.CULL_DISABLED
		mat.depth_draw_mode = BaseMaterial3D.DEPTH_DRAW_DISABLED
	mat.albedo_color = Color(c.r, c.g, c.b, alpha)
	var mi := MeshInstance3D.new()
	mi.mesh = am
	mi.material_override = mat
	add_child(mi)


## The bands of a value over a surface: each fragment takes the colour of the highest level its value reaches, and a
## fragment below the first level isn't drawn, so the object under it shows.
var _surface_shader: Shader


func _surface_material(levels: Array, colors: Array, which := 0) -> ShaderMaterial:
	if _surface_shader == null:
		_surface_shader = Shader.new()
		_surface_shader.code = """
shader_type spatial;
render_mode cull_disabled;
uniform int count = 0;
uniform int which = 0;
uniform float levels[8];
uniform vec3 colors[8];
uniform bool use_frame = false;
uniform float frame_value = 0.0;
void fragment() {
	float v = use_frame ? frame_value : (which == 0 ? UV.x : UV.y);
	int band = -1;
	for (int i = 0; i < 8; i++) {
		if (i < count && v >= levels[i]) { band = i; }
	}
	if (band < 0) { discard; }
	ALBEDO = colors[band];
	// part of the colour glows, so that a band reads as in the legend on the side in shadow too
	EMISSION = colors[band] * 0.45;
	ROUGHNESS = 0.85;
}
"""
	var mat := ShaderMaterial.new()
	mat.shader = _surface_shader
	_set_bands(mat, levels, colors, which)
	return mat


## Sets the bands a surface's material draws: the levels, their colours and which value of the vertices (0 or 1).
func _set_bands(mat: ShaderMaterial, levels: Array, colors: Array, which: int) -> void:
	var lv := PackedFloat32Array()
	var cv := PackedVector3Array()
	for i in mini(8, levels.size()):
		lv.append(float(levels[i]))
		var c := Color.from_string(str(colors[mini(i, colors.size() - 1)]), Color.ORANGE) if colors.size() > 0 else Color.ORANGE
		cv.append(Vector3(c.r, c.g, c.b))
	while lv.size() < 8:
		lv.append(1e30)
		cv.append(Vector3.ZERO)
	mat.set_shader_parameter("count", mini(8, levels.size()))
	mat.set_shader_parameter("levels", lv)
	mat.set_shader_parameter("colors", cv)
	mat.set_shader_parameter("which", which)


## The surfaces of the effect that have views (the heat flux and the wall temperature): their materials and views, and
## the view they show.
var _surfaces: Array = []
var surface_view := 0
## The nodes of the items that belong to one view (their labels), by view.
var _view_nodes := {}
## The legend's parts of each view (title, entries, note), by view, and the buttons of its switch.
var _legend_views := {}
var _view_buttons: Array = []


## A surface of the plant coloured by a value at each vertex (the heat flux of a fire on the shells it heats), in bands,
## a few centimetres out from the surface along its normals so that it covers the object. "views" gives up to two
## values per vertex, each with its levels and colours ("values", "levels" and "colors" alone make one view).
func _surface(it: Dictionary) -> void:
	var v: Array = it.get("vertices", [])
	var nrm: Array = it.get("normals", [])
	var t: Array = it.get("triangles", [])
	var views: Array = it.get("views", [])
	if views.is_empty():
		views = [{"values": it.get("values", []), "levels": it.get("levels", []), "colors": it.get("colors", [])}]
	var vals: Array = views[0].get("values", [])
	var vals2: Array = views[1].get("values", []) if views.size() > 1 else []
	var n := int(v.size() / 3)
	if n < 3 or t.size() < 3 or vals.size() < n:
		return
	var verts := PackedVector3Array()
	var normals := PackedVector3Array()
	var uvs := PackedVector2Array()
	for i in n:
		var p := SceneBuilder.g(Vector3(float(v[3 * i]), float(v[3 * i + 1]), float(v[3 * i + 2])) * MM)
		var d := Vector3.UP
		if nrm.size() >= 3 * n:
			d = SceneBuilder.g(Vector3(float(nrm[3 * i]), float(nrm[3 * i + 1]), float(nrm[3 * i + 2]))).normalized()
		verts.append(p + d * 0.04)
		normals.append(d)
		uvs.append(Vector2(float(vals[i]), float(vals2[i]) if vals2.size() >= n else 0.0))
		if i % 16 == 0:
			_keep(p)
	var idx := PackedInt32Array()
	for i in t:
		idx.append(int(i))
	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = verts
	arrays[Mesh.ARRAY_NORMAL] = normals
	arrays[Mesh.ARRAY_TEX_UV] = uvs
	arrays[Mesh.ARRAY_INDEX] = idx
	var am := ArrayMesh.new()
	am.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
	var mi := MeshInstance3D.new()
	mi.mesh = am
	var mat := _surface_material(views[0].get("levels", []), views[0].get("colors", []), 0)
	mi.material_override = mat
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mi)
	_surfaces.append({"node": mi, "mat": mat, "views": views})
	# a surface whose views carry "frames" (one value for the whole surface at each step of a run in time, the
	# temperature of a steel part during a fire) plays them along the playback in "seconds"
	for vw in views:
		if vw is Dictionary and not (vw.get("frames", []) as Array).is_empty():
			_anim.append({"node": mi, "kind": "frames", "mat": mat, "views": views, "dur": maxf(1.0, float(it.get("seconds", 20.0))), "cycle": _msg_cycle})
			break


## Shows one view of the surfaces (0 the heat flux, 1 the wall temperature): their bands, the labels of that view and its
## part of the legend.
func set_surface_view(k: int) -> void:
	surface_view = k
	for sf in _surfaces:
		var views: Array = sf["views"]
		var node: MeshInstance3D = sf["node"]
		if not is_instance_valid(node):
			continue
		node.visible = k < views.size()
		if k < views.size():
			_set_bands(sf["mat"], views[k].get("levels", []), views[k].get("colors", []), k)
	for key in _view_nodes.keys():
		if is_instance_valid(_view_nodes[key]):
			(_view_nodes[key] as Node3D).visible = int(key) == k
	for key in _legend_views.keys():
		if is_instance_valid(_legend_views[key]):
			(_legend_views[key] as Control).visible = int(key) == k
	for i in _view_buttons.size():
		if is_instance_valid(_view_buttons[i]):
			(_view_buttons[i] as Button).set_pressed_no_signal(i == k)


func _cloud(it: Dictionary) -> void:
	var secs: Array = it.get("sections", [])
	if secs.size() < 2:
		return
	var c := _color(it, "#f2c94c")
	var centres := PackedVector3Array()
	var widths := PackedFloat32Array()
	var heights := PackedFloat32Array()
	for s in secs:
		if not (s is Array) or s.size() < 5:
			continue
		centres.append(SceneBuilder.g(Vector3(float(s[0]), float(s[1]), float(s[2])) * MM))
		widths.append(maxf(0.02, float(s[3]) * MM))
		heights.append(maxf(0.02, float(s[4]) * MM))
	if centres.size() < 2:
		return
	var mat := StandardMaterial3D.new()
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	mat.depth_draw_mode = BaseMaterial3D.DEPTH_DRAW_DISABLED
	mat.albedo_color = Color(c.r, c.g, c.b, 0.3)
	if bool(it.get("puff", false)):
		# a puff: a cloud that moves down the axis, as wide as the axis says where it is
		var mesh := SphereMesh.new()
		mesh.radius = 1.0
		mesh.height = 1.0
		mesh.is_hemisphere = true
		var mi := MeshInstance3D.new()
		mi.mesh = mesh
		mi.material_override = mat
		add_child(mi)
		_anim.append({"node": mi, "kind": "puff", "centres": centres, "widths": widths, "heights": heights})
		# and the track it leaves, faint
		var track := mat.duplicate() as StandardMaterial3D
		track.albedo_color = Color(c.r, c.g, c.b, 0.1)
		_tube(centres, widths, heights, track)
	else:
		# a continuous cloud grows from the leak: its tube hangs from a pivot at the source, which scales up
		var pivot := Node3D.new()
		pivot.position = centres[0]
		add_child(pivot)
		var before := get_child_count()
		_tube(centres, widths, heights, mat)
		var tube := get_child(before)
		remove_child(tube)
		pivot.add_child(tube)
		tube.position = -centres[0]
		_anim.append({"node": pivot, "kind": "spread", "grow": 7.0, "hold": 4.0})
	for i in centres.size():
		_keep(centres[i] + Vector3(widths[i], heights[i], widths[i]))
		_keep(centres[i] - Vector3(widths[i], 0, widths[i]))


## A half-elliptic tube along points on the ground, with its half width and height at each.
func _tube(centres: PackedVector3Array, widths: PackedFloat32Array, heights: PackedFloat32Array, mat: Material) -> void:
	var n := 20
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var rings: Array = []
	for i in centres.size():
		var ahead := centres[mini(i + 1, centres.size() - 1)] - centres[maxi(i - 1, 0)]
		ahead.y = 0
		ahead = ahead.normalized() if ahead.length() > 1e-6 else Vector3.RIGHT
		var side := Vector3.UP.cross(ahead).normalized()
		var ring := PackedVector3Array()
		for j in n + 1:
			var a := PI * float(j) / float(n)
			ring.append(centres[i] + side * widths[i] * cos(a) + Vector3.UP * heights[i] * sin(a))
		rings.append(ring)
	for i in rings.size() - 1:
		var r0: PackedVector3Array = rings[i]
		var r1: PackedVector3Array = rings[i + 1]
		for j in n:
			st.add_vertex(r0[j])
			st.add_vertex(r1[j])
			st.add_vertex(r1[j + 1])
			st.add_vertex(r0[j])
			st.add_vertex(r1[j + 1])
			st.add_vertex(r0[j + 1])
	var mi := MeshInstance3D.new()
	mi.mesh = st.commit()
	mi.material_override = mat
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mi)


## A hazardous area of IEC 60079-10-1: a sphere round the source, or for a heavy gas a low
## cylinder on the ground; zone 0 red, zone 1 orange, zone 2 yellow.
func _zone(it: Dictionary) -> void:
	var at := SceneBuilder.vec(it.get("at", [0, 0, 0]))
	var r := float(it.get("r", 0)) * MM
	if r <= 0.0:
		return
	var z := int(it.get("zone", 2))
	var c := Color(0.88, 0.19, 0.19, 0.35) if z == 0 else (Color(0.91, 0.35, 0.05, 0.3) if z == 1 else Color(0.99, 0.77, 0.1, 0.22))
	var mat := StandardMaterial3D.new()
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	mat.depth_draw_mode = BaseMaterial3D.DEPTH_DRAW_DISABLED
	mat.albedo_color = c
	var mi := MeshInstance3D.new()
	if bool(it.get("heavy", false)):
		var cyl := CylinderMesh.new()
		cyl.top_radius = r
		cyl.bottom_radius = r
		cyl.height = minf(1.0, r)
		cyl.radial_segments = 32
		mi.mesh = cyl
		mi.position = Vector3(at.x, cyl.height / 2.0, at.z)
	else:
		var sph := SphereMesh.new()
		sph.radius = r
		sph.height = 2.0 * r
		sph.radial_segments = 24
		sph.rings = 12
		mi.mesh = sph
		mi.position = at
	mi.material_override = mat
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mi)
	_keep(at + Vector3(r, r, r))
	_keep(at - Vector3(r, minf(r, at.y), r))


## A building of the site wrapped in a translucent box of its colour (the siting of the occupied buildings), with its label.
func _building(it: Dictionary) -> void:
	var at := SceneBuilder.vec(it.get("at", [0, 0, 0]))
	var w := float(it.get("w", 0)) * MM
	var d := float(it.get("d", 0)) * MM
	var h := float(it.get("h", 4000)) * MM
	if w <= 0.0 or d <= 0.0:
		return
	var c := _color(it, "#868e96")
	var mat := StandardMaterial3D.new()
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	mat.depth_draw_mode = BaseMaterial3D.DEPTH_DRAW_DISABLED
	mat.albedo_color = Color(c.r, c.g, c.b, 0.45)
	var box := BoxMesh.new()
	box.size = Vector3(w + 1.0, h + 1.0, d + 1.0)
	var mi := MeshInstance3D.new()
	mi.mesh = box
	mi.material_override = mat
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	mi.position = Vector3(at.x, (h + 1.0) / 2.0, at.z)
	mi.rotation.y = deg_to_rad(float(it.get("rot", 0)))
	add_child(mi)
	var text := str(it.get("label", ""))
	if text != "":
		_label(text, Vector3(at.x, h + 4.0, at.z), c, 28)
	var r := 0.5 * sqrt(w * w + d * d)
	_keep(Vector3(at.x + r, h + 6.0, at.z + r))
	_keep(Vector3(at.x - r, 0.0, at.z - r))


## The jet of a leak: a vapour jet whose speed and density of particles follow the release rate ("rate", kg/s), and for a
## two-phase or liquid release ("phase" other than "Gas") the droplets that fall out of it.
func _spray(it: Dictionary) -> void:
	var at := SceneBuilder.vec(it.get("at", [0, 0, 0]))
	var d := SceneBuilder.dir(it.get("dir", [1, 0, 0]))
	var rate := maxf(0.0, float(it.get("rate", 1.0)))
	var speed := clampf(10.0 + 9.0 * log(1.0 + rate) / log(10.0), 8.0, 40.0)
	var p := GPUParticles3D.new()
	p.position = at
	var pm := ParticleProcessMaterial.new()
	pm.direction = d
	pm.spread = 6.0
	pm.initial_velocity_min = 0.7 * speed
	pm.initial_velocity_max = speed
	pm.gravity = Vector3(0, -1.0, 0)
	pm.scale_min = 0.4
	pm.scale_max = 1.6
	var ramp := Gradient.new()
	ramp.set_color(0, Color(1, 1, 1, 0.8))
	ramp.set_color(ramp.get_point_count() - 1, Color(1, 1, 1, 0.0))
	var gt := GradientTexture1D.new()
	gt.gradient = ramp
	pm.color_ramp = gt
	p.process_material = pm
	var quad := QuadMesh.new()
	quad.size = Vector2(0.6, 0.6)
	var qm := StandardMaterial3D.new()
	qm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	qm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	qm.billboard_mode = BaseMaterial3D.BILLBOARD_PARTICLES
	qm.vertex_color_use_as_albedo = true
	qm.albedo_texture = PlantLife._radial(Color(1, 1, 1, 0.9))
	quad.material = qm
	p.draw_pass_1 = quad
	p.amount = clampi(int(60.0 + 40.0 * rate), 60, 400)
	p.lifetime = 0.8
	p.preprocess = 1.0
	add_child(p)
	var phase := str(it.get("phase", "Gas"))
	if phase != "Gas" and phase != "":
		var drops := GPUParticles3D.new()
		drops.position = at
		var dm := ParticleProcessMaterial.new()
		dm.direction = d
		dm.spread = 10.0
		dm.initial_velocity_min = 0.35 * speed
		dm.initial_velocity_max = 0.6 * speed
		dm.gravity = Vector3(0, -9.8, 0)
		dm.scale_min = 0.15
		dm.scale_max = 0.45
		var dramp := Gradient.new()
		dramp.set_color(0, Color(0.85, 0.92, 1.0, 0.9))
		dramp.set_color(dramp.get_point_count() - 1, Color(0.85, 0.92, 1.0, 0.2))
		var dgt := GradientTexture1D.new()
		dgt.gradient = dramp
		dm.color_ramp = dgt
		drops.process_material = dm
		var dq := QuadMesh.new()
		dq.size = Vector2(0.25, 0.25)
		var dmat := qm.duplicate() as StandardMaterial3D
		dq.material = dmat
		drops.draw_pass_1 = dq
		drops.amount = clampi(int(40.0 + 30.0 * rate), 40, 300)
		drops.lifetime = 1.6
		drops.preprocess = 1.6
		add_child(drops)


# --- blast, rings and outlines ------------------------------------------------------------------

func _blast(it: Dictionary) -> void:
	var at := SceneBuilder.vec(it.get("at", [0, 0, 0]))
	var r := float(it.get("r", 0)) * MM
	if r <= 0.0:
		return
	var mesh := SphereMesh.new()
	mesh.radius = 1.0
	mesh.height = 1.0
	mesh.is_hemisphere = true
	var mat := StandardMaterial3D.new()
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	mat.depth_draw_mode = BaseMaterial3D.DEPTH_DRAW_DISABLED
	mat.albedo_color = Color(1.0, 0.85, 0.6, 0.25)
	var mi := MeshInstance3D.new()
	mi.mesh = mesh
	mi.material_override = mat
	mi.position = Vector3(at.x, 0.0, at.z)
	add_child(mi)
	_anim.append({"node": mi, "kind": "blast", "r": r, "mat": mat})
	_keep(at + Vector3(r, r, r))
	_keep(at - Vector3(r, 0, r))


func _ring(it: Dictionary) -> void:
	var at := SceneBuilder.vec(it.get("at", [0, 0, 0]))
	var r := float(it.get("r", 0)) * MM
	if r <= 0.0:
		return
	var pts := PackedVector3Array()
	var n := clampi(int(r * 1.5), 48, 256)
	for i in n:
		var a := TAU * float(i) / float(n)
		pts.append(Vector3(at.x + r * cos(a), 0.08, at.z + r * sin(a)))
	_outline(pts, _color(it, "#c92a2a"), str(it.get("text", "")), true, bool(it.get("frame", true)))


## A closed outline on the ground: a flat ribbon (wide enough to see from afar), with its label at the far end.
func _outline(pts: PackedVector3Array, c: Color, text: String, closed: bool = true, frame := true) -> void:
	if pts.size() < (3 if closed else 2):
		return
	var box := AABB(pts[0], Vector3.ZERO)
	for p in pts:
		box = box.expand(p)
	var w := clampf(maxf(box.size.x, box.size.z) / 250.0, 0.12, 3.0)
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var n := pts.size()
	var m := n if closed else n - 1
	for i in m:
		var p0 := pts[i]
		var p1 := pts[(i + 1) % n]
		var dirv := (p1 - p0)
		dirv.y = 0
		if dirv.length() < 1e-6:
			continue
		var side := Vector3.UP.cross(dirv.normalized()) * (w / 2.0)
		st.add_vertex(p0 - side)
		st.add_vertex(p1 - side)
		st.add_vertex(p1 + side)
		st.add_vertex(p0 - side)
		st.add_vertex(p1 + side)
		st.add_vertex(p0 + side)
	var mat := StandardMaterial3D.new()
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	mat.albedo_color = c
	mat.render_priority = 2
	var mi := MeshInstance3D.new()
	mi.mesh = st.commit()
	mi.material_override = mat
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mi)
	# a ring of a reach can be wider than the scene it belongs to: with "frame" false it doesn't widen the view
	if frame:
		for p in pts:
			_keep(p)
	if text != "":
		# the label at the point of the outline farthest down the +x side of the box
		var far := pts[0]
		for p in pts:
			if p.x > far.x:
				far = p
		_label(text, far + Vector3(0, 1.0, 0), c, 30)


func _label(text: String, at: Vector3, c: Color, size: int) -> void:
	# the text on a light panel with a border in the color of what it names; a long text (the title of
	# a study's picture) wraps at about 50 characters, so it doesn't run across the whole window
	var label := _LabelBox.make(text, c, size, 0.0009, true, 28.0 * size)
	label.set_meta("declutter_rank", 1)
	label.position = at
	add_child(label)


# --- a flare stack and its radiation field ------------------------------------------------------

func _steel(c: Color, metal := 0.55) -> StandardMaterial3D:
	var mat := StandardMaterial3D.new()
	mat.albedo_color = c
	mat.metallic = metal
	mat.roughness = 0.5
	return mat


func _cylinder(a: Vector3, b: Vector3, r: float, mat: Material, segments := 24) -> void:
	var length := a.distance_to(b)
	if length < 0.01:
		return
	var mesh := CylinderMesh.new()
	mesh.top_radius = r
	mesh.bottom_radius = r
	mesh.height = length
	mesh.radial_segments = segments
	mesh.rings = 1
	var mi := MeshInstance3D.new()
	mi.mesh = mesh
	mi.material_override = mat
	mi.basis = _along((b - a).normalized())
	mi.position = (a + b) / 2.0
	add_child(mi)


## A flare stack at its real size: the foundation, the riser at its diameter, the tip with its wind
## shield, the platform under the tip with its rail and the ladder up to it, the top in red and white
## bands when the stack is taller than 45 m (aviation marking), and a derrick of three legs around a
## stack taller than 80 m.
func _stack(it: Dictionary) -> void:
	var base := SceneBuilder.vec(it.get("at", [0, 0, 0]))
	var h := float(it.get("h", 30000)) * MM
	var r := maxf(float(it.get("d", 600)) * MM / 2.0, 0.12)
	var rt := maxf(float(it.get("tip_d", 0)) * MM / 2.0, r)
	if h <= 0.5:
		return
	var first := get_child_count()
	var grey := _steel(Color(0.56, 0.58, 0.6))
	var dark := _steel(Color(0.25, 0.26, 0.28), 0.7)
	var concrete := _steel(Color(0.62, 0.61, 0.58), 0.0)
	concrete.roughness = 0.95
	# the foundation
	var foot := MeshInstance3D.new()
	var fb := BoxMesh.new()
	var fw := maxf(4.0 * r + 2.0, 3.0)
	fb.size = Vector3(fw, 0.6, fw)
	foot.mesh = fb
	foot.material_override = concrete
	foot.position = base + Vector3(0, 0.3, 0)
	add_child(foot)
	# the riser, banded near the top when it is tall
	var tip_len := maxf(3.0 * rt, 1.5)
	var riser_top := h - tip_len
	if h > 45.0:
		var banded := riser_top * 0.3
		_cylinder(base, base + Vector3(0, riser_top - banded, 0), r, grey)
		var red := _steel(Color(0.85, 0.16, 0.12), 0.2)
		var white := _steel(Color(0.95, 0.95, 0.93), 0.2)
		var n := 7
		for i in n:
			var y0 := riser_top - banded + banded * float(i) / float(n)
			var y1 := riser_top - banded + banded * float(i + 1) / float(n)
			_cylinder(base + Vector3(0, y0, 0), base + Vector3(0, y1, 0), r * 1.01, red if i % 2 == 0 else white)
	else:
		_cylinder(base, base + Vector3(0, riser_top, 0), r, grey)
	# the tip and its wind shield
	_cylinder(base + Vector3(0, riser_top, 0), base + Vector3(0, h, 0), rt, dark)
	_cylinder(base + Vector3(0, h - 0.35 * tip_len, 0), base + Vector3(0, h, 0), rt * 1.35, dark)
	# the pilot line up the riser
	_cylinder(base + Vector3(r + 0.12, 0.6, 0), base + Vector3(r + 0.12, h - 0.2, 0), 0.04, dark, 8)
	# the platform under the tip, its rail and the ladder
	var py := riser_top - 1.2
	var pr := r + 1.3
	var plat := MeshInstance3D.new()
	var pm := CylinderMesh.new()
	pm.top_radius = pr
	pm.bottom_radius = pr
	pm.height = 0.12
	pm.radial_segments = 32
	plat.mesh = pm
	plat.material_override = grey
	plat.position = base + Vector3(0, py, 0)
	add_child(plat)
	var rail := MeshInstance3D.new()
	var tm := TorusMesh.new()
	tm.inner_radius = pr - 0.04
	tm.outer_radius = pr + 0.04
	tm.rings = 48
	rail.mesh = tm
	rail.material_override = dark
	rail.position = base + Vector3(0, py + 1.1, 0)
	add_child(rail)
	for i in 8:
		var a := TAU * float(i) / 8.0
		var p := base + Vector3(pr * cos(a), py, pr * sin(a))
		_cylinder(p, p + Vector3(0, 1.1, 0), 0.03, dark, 6)
	var lx := -(r + 0.45)
	_cylinder(base + Vector3(lx, 0.6, -0.25), base + Vector3(lx, py, -0.25), 0.03, dark, 6)
	_cylinder(base + Vector3(lx, 0.6, 0.25), base + Vector3(lx, py, 0.25), 0.03, dark, 6)
	var rung := 0.6
	while rung < py:
		_cylinder(base + Vector3(lx, rung, -0.25), base + Vector3(lx, rung, 0.25), 0.02, dark, 4)
		rung += 0.6 if py < 30.0 else 1.2
	# a derrick around a tall stack
	if h > 80.0:
		var spread := 0.16 * h
		var top_r := r + 1.0
		var legs := []
		for i in 3:
			var a := TAU * float(i) / 3.0 + PI / 6.0
			legs.append([base + Vector3(spread * cos(a), 0, spread * sin(a)), base + Vector3(top_r * cos(a), riser_top, top_r * sin(a))])
			_cylinder(legs[i][0], legs[i][1], 0.35, grey, 8)
		var levels := int(riser_top / 12.0)
		for k in range(1, levels + 1):
			var f := float(k) / float(levels + 1)
			for i in 3:
				var p0: Vector3 = (legs[i][0] as Vector3).lerp(legs[i][1], f)
				var p1: Vector3 = (legs[(i + 1) % 3][0] as Vector3).lerp(legs[(i + 1) % 3][1], f)
				_cylinder(p0, p1, 0.12, grey, 6)
	var text := str(it.get("label", ""))
	if text != "":
		_label(text, base + Vector3(0, h * 0.5, 0) + Vector3(fw, 0, 0), Color(0.2, 0.22, 0.25), 28)
	_keep(base + Vector3(fw, 0, fw))
	_keep(base - Vector3(fw, 0, fw))
	_keep(base + Vector3(0, h + 2.0, 0))
	kinds.append("stack")
	# a stack DWSIM lets the user move: the parts it is made of, for the picking
	if bool(it.get("movable", false)) and str(it.get("id", "")) != "":
		_movable_id = str(it.get("id", ""))
		_movable_base = base
		_movable_parts.clear()
		for i in range(first, get_child_count()):
			_movable_parts.append(get_child(i))


## The colours of a field: a band for each level crossed, transparent below the first one.
static func _band_image(it: Dictionary, cols: int, rows: int, flip_rows: bool) -> Image:
	var vals: Array = it.get("values", [])
	var levels: Array = it.get("levels", [])
	var colors: Array = it.get("colors", [])
	var alpha := float(it.get("alpha", 0.4))
	var cs: Array = []
	for c in colors:
		var cc := Color.from_string(str(c), Color.ORANGE)
		cc.a = alpha
		cs.append(cc)
	var img := Image.create_empty(cols, rows, false, Image.FORMAT_RGBA8)
	img.fill(Color(0, 0, 0, 0))
	for j in rows:
		for i in cols:
			var k := j * cols + i
			if k >= vals.size():
				continue
			var v := float(vals[k])
			var band := -1
			for l in levels.size():
				if v >= float(levels[l]):
					band = l
			if band >= 0 and band < cs.size():
				img.set_pixel(i, rows - 1 - j if flip_rows else j, cs[band])
	return img


static func _field_material(img: Image) -> StandardMaterial3D:
	var mat := StandardMaterial3D.new()
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	mat.depth_draw_mode = BaseMaterial3D.DEPTH_DRAW_DISABLED
	mat.albedo_texture = ImageTexture.create_from_image(img)
	mat.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR
	mat.render_priority = 1
	return mat


## A field over the ground (or at an elevation), coloured by bands: the values come node by node, row
## by row from (x0, y0), in the DWSIM frame.
func _heatmap(it: Dictionary) -> void:
	var nx := int(it.get("nx", 0))
	var ny := int(it.get("ny", 0))
	var dx := float(it.get("dx", 0)) * MM
	var dy := float(it.get("dy", 0)) * MM
	if nx < 2 or ny < 2 or dx <= 0.0 or dy <= 0.0:
		return
	var x0 := float(it.get("x0", 0)) * MM
	var y0 := float(it.get("y0", 0)) * MM
	var z := float(it.get("z", 0)) * MM
	var w := dx * float(nx - 1)
	var d := dy * float(ny - 1)
	# the image's first row is the north edge (Godot -z)
	var mi := MeshInstance3D.new()
	var pm := PlaneMesh.new()
	pm.size = Vector2(w, d)
	mi.mesh = pm
	mi.material_override = _field_material(_band_image(it, nx, ny, true))
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	mi.position = SceneBuilder.g(Vector3(x0 + w / 2.0, y0 + d / 2.0, z)) + Vector3(0, 0.05, 0)
	add_child(mi)
	_keep(SceneBuilder.g(Vector3(x0, y0, z)))
	_keep(SceneBuilder.g(Vector3(x0 + w, y0 + d, z)))
	kinds.append("heatmap")


## A vertical section through a point along a direction, coloured by bands: the values come node by
## node, row by row from (s0, z0), with s along the direction.
func _section(it: Dictionary) -> void:
	var ns := int(it.get("ns", 0))
	var nz := int(it.get("nz", 0))
	var ds := float(it.get("ds", 0)) * MM
	var dz := float(it.get("dz", 0)) * MM
	if ns < 2 or nz < 2 or ds <= 0.0 or dz <= 0.0:
		return
	var at := SceneBuilder.vec(it.get("at", [0, 0, 0]))
	var dir_a: Array = it.get("dir", [1, 0])
	var u := SceneBuilder.g(Vector3(float(dir_a[0]), float(dir_a[1]), 0.0)).normalized()
	var s0 := float(it.get("s0", 0)) * MM
	var z0 := float(it.get("z0", 0)) * MM
	var w := ds * float(ns - 1)
	var h := dz * float(nz - 1)
	var mi := MeshInstance3D.new()
	var qm := QuadMesh.new()
	qm.size = Vector2(w, h)
	mi.mesh = qm
	# the image's first row is the top of the section
	mi.material_override = _field_material(_band_image(it, ns, nz, true))
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	mi.basis = Basis(u, Vector3.UP, u.cross(Vector3.UP))
	mi.position = at + u * (s0 + w / 2.0) + Vector3(0, z0 + h / 2.0, 0)
	add_child(mi)
	_keep(at + u * s0 + Vector3(0, z0 + h, 0))
	_keep(at + u * (s0 + w))
	kinds.append("section")


## A curve in space: a ribbon at right angles to a normal (up for a curve on the ground, the normal of
## its plane for a curve on a section), with its label at its highest point, or at its farthest point
## along +x when it is flat.
func _polyline(it: Dictionary) -> void:
	var pts := PackedVector3Array()
	for p in it.get("points", []):
		pts.append(SceneBuilder.vec(p))
	var closed := bool(it.get("closed", false))
	if pts.size() < (3 if closed else 2):
		return
	var nrm_a: Array = it.get("normal", [0, 0, 1])
	var nrm := SceneBuilder.g(Vector3(float(nrm_a[0]), float(nrm_a[1]), float(nrm_a[2]))).normalized()
	var flat := absf(nrm.dot(Vector3.UP)) > 0.9
	var box := AABB(pts[0], Vector3.ZERO)
	for p in pts:
		box = box.expand(p)
	var w := float(it.get("w", 0)) * MM
	if w <= 0.0:
		w = clampf(box.get_longest_axis_size() / 250.0, 0.12, 3.0)
	var lift := Vector3(0, 0.08, 0) if flat else nrm * 0.05
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var n := pts.size()
	var m := n if closed else n - 1
	for i in m:
		var p0 := pts[i] + lift
		var p1 := pts[(i + 1) % n] + lift
		var dv := p1 - p0
		if dv.length() < 1e-6:
			continue
		var side := dv.normalized().cross(nrm).normalized() * (w / 2.0)
		st.add_vertex(p0 - side)
		st.add_vertex(p1 - side)
		st.add_vertex(p1 + side)
		st.add_vertex(p0 - side)
		st.add_vertex(p1 + side)
		st.add_vertex(p0 + side)
	var c := _color(it, "#e8590c")
	var mat := StandardMaterial3D.new()
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	mat.albedo_color = c
	mat.render_priority = 2
	var mi := MeshInstance3D.new()
	mi.mesh = st.commit()
	mi.material_override = mat
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mi)
	for p in pts:
		_keep(p)
	var text := str(it.get("text", ""))
	if text != "":
		var at := pts[0]
		for p in pts:
			if (flat and p.x > at.x) or (not flat and p.y > at.y):
				at = p
		_label(text, at + Vector3(0, 1.0, 0), c, int(it.get("size", 26)))


## A jet of water or foam from a nozzle: a tube along its path (a glassy coherent jet up to the point "break", then a
## widening spray), the water racing along it, drops that drift off the spray, the mist at the nozzle and where the
## jet lands, the splash, and the sounds of the jet and the landing. A jet that falls short is red and ends on the
## ground. The jet runs out from the nozzle along its path once its delay has passed.
func _waterjet(it: Dictionary) -> void:
	var pts := PackedVector3Array()
	for p in it.get("points", []):
		pts.append(SceneBuilder.vec(p))
	if pts.size() < 2:
		return
	var brk := int(it.get("break", -1))
	if brk < 0 or brk >= pts.size():
		brk = pts.size() - 1
	var foam := bool(it.get("foam", false))
	var monitor := bool(it.get("monitor", false))
	var lpm := maxf(float(it.get("lpm", 400.0)), 1.0)
	var c := _color(it, "#1c7ed6")
	# a real jet of a few centimetres is lost at the scale of a plant: the tube is drawn at least 25 cm thick
	var r0 := maxf(float(it.get("w", 30)) * MM * 0.5, 0.25)
	# the length along the path, for the streaks and for how far the jet has run
	var along := PackedFloat32Array()
	along.append(0.0)
	for i in range(1, pts.size()):
		along.append(along[i - 1] + pts[i].distance_to(pts[i - 1]))
	var total := maxf(along[pts.size() - 1], 0.01)
	var tangents := PackedVector3Array()
	for i in pts.size():
		var tng: Vector3
		if i == 0:
			tng = pts[1] - pts[0]
		elif i == pts.size() - 1:
			tng = pts[i] - pts[i - 1]
		else:
			tng = pts[i + 1] - pts[i - 1]
		tangents.append(tng.normalized())
	var radii := PackedFloat32Array()
	for i in pts.size():
		# after the breakup the drops spread: the tube widens to four times its width at the end
		var r := r0
		if i > brk:
			var f := (along[i] - along[brk]) / maxf(total - along[brk], 0.01)
			r = r0 * (1.0 + 3.0 * f)
		radii.append(r)
	var sides := 12
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var rings: Array = []
	for i in pts.size():
		var side := tangents[i].cross(Vector3.UP)
		if side.length() < 1e-4:
			side = Vector3.RIGHT
		side = side.normalized()
		var up := side.cross(tangents[i]).normalized()
		var ring := []
		for k in sides:
			var a := TAU * float(k) / float(sides)
			ring.append(pts[i] + (side * cos(a) + up * sin(a)) * radii[i])
		rings.append(ring)
	for i in range(pts.size() - 1):
		var v0 := along[i] / total
		var v1 := along[i + 1] / total
		for k in sides:
			var k1 := (k + 1) % sides
			var u0 := float(k) / float(sides)
			var u1 := float(k + 1) / float(sides)
			var a0: Vector3 = rings[i][k]
			var a1: Vector3 = rings[i][k1]
			var b0: Vector3 = rings[i + 1][k]
			var b1: Vector3 = rings[i + 1][k1]
			st.set_uv(Vector2(u0, v0))
			st.add_vertex(a0)
			st.set_uv(Vector2(u0, v1))
			st.add_vertex(b0)
			st.set_uv(Vector2(u1, v1))
			st.add_vertex(b1)
			st.set_uv(Vector2(u0, v0))
			st.add_vertex(a0)
			st.set_uv(Vector2(u1, v1))
			st.add_vertex(b1)
			st.set_uv(Vector2(u1, v0))
			st.add_vertex(a1)
	st.generate_normals()
	if _jet_shader == null:
		_jet_shader = Shader.new()
		_jet_shader.code = """
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
uniform vec4 tint : source_color = vec4(0.3, 0.6, 1.0, 1.0);
uniform float reveal = 1.0;
uniform float spread_from = 1.0;
uniform float length_m = 30.0;
uniform float speed = 12.0;
uniform float foam = 0.0;
varying float spray;
float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float noise(vec2 p) {
	vec2 i = floor(p); vec2 f = fract(p); f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}
void vertex() {
	spray = smoothstep(spread_from, 1.0, UV.y);
	// the coherent jet ripples a little, the spray boils
	float w = sin(UV.y * length_m * 1.7 - TIME * speed) * 0.015 + (noise(vec2(UV.x * 6.0, UV.y * length_m * 0.8 - TIME * speed * 0.3)) - 0.5) * 0.45 * spray;
	VERTEX += NORMAL * w;
}
void fragment() {
	if (UV.y > reveal) { discard; }
	// the head of the jet that is running out is torn and bright
	float head = smoothstep(reveal - 0.04, reveal, UV.y) * step(reveal, 0.999);
	vec2 q = vec2(UV.x * 8.0, UV.y * length_m * 0.6 - TIME * speed * 0.35);
	float streak = noise(q) * 0.6 + noise(q * 2.7 + vec2(3.1, 0.0)) * 0.4;
	float edge = clamp(abs(dot(NORMAL, VIEW)), 0.0, 1.0);
	float fres = pow(1.0 - edge, 2.0);
	vec3 water = mix(tint.rgb, vec3(0.93, 0.97, 1.0), 0.25 + 0.55 * spray + 0.25 * streak);
	water = mix(water, vec3(1.0), foam * (0.6 + 0.3 * streak));
	ALBEDO = water + fres * 0.35 + head * 0.4;
	float holes = mix(1.0, smoothstep(0.25, 0.75, streak), spray * 0.85);
	ALPHA = clamp((0.62 + 0.3 * fres) * mix(1.0, 0.5, spray) * holes, 0.0, 1.0);
}
"""
	var mat := ShaderMaterial.new()
	mat.shader = _jet_shader
	mat.set_shader_parameter("tint", c)
	mat.set_shader_parameter("spread_from", along[brk] / total)
	mat.set_shader_parameter("length_m", total)
	mat.set_shader_parameter("speed", clampf(total / 3.0, 6.0, 24.0))
	mat.set_shader_parameter("foam", 1.0 if foam else 0.0)
	var mi := MeshInstance3D.new()
	mi.mesh = st.commit()
	mi.material_override = mat
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mi)
	for p in pts:
		_keep(p)
	var tail: Array = []
	var drop_col := Color(1, 1, 1) if foam else Color(0.88, 0.94, 1.0)
	# the drops that drift off the spray, along the part of the path after the breakup
	if brk < pts.size() - 1:
		var n_pts := 96
		var pos_img := Image.create_empty(n_pts, 1, false, Image.FORMAT_RGBF)
		var dir_img := Image.create_empty(n_pts, 1, false, Image.FORMAT_RGBF)
		var rng := RandomNumberGenerator.new()
		rng.seed = int(total * 100.0)
		for k in n_pts:
			var s := lerpf(along[brk], total, rng.randf())
			var j := brk
			while j < pts.size() - 2 and along[j + 1] < s:
				j += 1
			var f := (s - along[j]) / maxf(along[j + 1] - along[j], 0.001)
			var p := pts[j].lerp(pts[j + 1], f)
			var rr := lerpf(radii[j], radii[j + 1], f)
			var off := Vector3(rng.randf_range(-1, 1), rng.randf_range(-1, 1), rng.randf_range(-1, 1)).normalized() * rr * rng.randf()
			var p2 := p + off
			pos_img.set_pixel(k, 0, Color(p2.x, p2.y, p2.z))
			var dv := tangents[j].lerp(tangents[j + 1], f).normalized()
			dir_img.set_pixel(k, 0, Color(dv.x, dv.y, dv.z))
		var drift := GPUParticles3D.new()
		var dm := ParticleProcessMaterial.new()
		dm.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_DIRECTED_POINTS
		dm.emission_point_texture = ImageTexture.create_from_image(pos_img)
		dm.emission_normal_texture = ImageTexture.create_from_image(dir_img)
		dm.emission_point_count = n_pts
		dm.direction = Vector3(1, 0, 0)
		dm.spread = 25.0
		dm.initial_velocity_min = 1.0
		dm.initial_velocity_max = 4.0
		dm.gravity = Vector3(0, -6.0, 0)
		dm.damping_min = 0.5
		dm.damping_max = 1.5
		dm.scale_min = 0.6
		dm.scale_max = 1.8
		dm.scale_curve = _curve([[0.0, 0.5], [0.4, 1.0], [1.0, 1.4]])
		dm.color_ramp = _ramp([[0.0, Color(drop_col, 0.0)], [0.15, Color(drop_col, 0.55)], [1.0, Color(drop_col, 0.0)]], false)
		drift.process_material = dm
		drift.draw_pass_1 = _particle_quad(false, 0.7 if not foam else 1.0)
		drift.amount = clampi(int(80.0 + lpm / 8.0), 80, 500)
		drift.lifetime = 1.1
		drift.local_coords = false
		drift.visibility_aabb = AABB(pts[0] - Vector3.ONE * (total + 10.0), Vector3.ONE * 2.0 * (total + 10.0))
		drift.emitting = false
		add_child(drift)
		tail.append(drift)
	# the mist at the nozzle
	var mist := GPUParticles3D.new()
	mist.position = pts[0]
	var mm := ParticleProcessMaterial.new()
	mm.direction = tangents[0]
	mm.spread = 20.0
	mm.initial_velocity_min = 0.5
	mm.initial_velocity_max = 2.0
	mm.gravity = Vector3(0, -0.5, 0)
	mm.scale_min = 0.5
	mm.scale_max = 1.2
	mm.color_ramp = _ramp([[0.0, Color(drop_col, 0.35)], [1.0, Color(drop_col, 0.0)]], false)
	mist.process_material = mm
	mist.draw_pass_1 = _particle_quad(false, 0.6)
	mist.amount = 24
	mist.lifetime = 0.8
	mist.emitting = false
	add_child(mist)
	tail.append(mist)
	# the splash where the jet lands: drops thrown back and up, and a cloud of mist that rolls away
	var end := pts[pts.size() - 1]
	var dirv := tangents[pts.size() - 1]
	var splash := GPUParticles3D.new()
	splash.position = end
	var pm := ParticleProcessMaterial.new()
	pm.direction = (-dirv + Vector3.UP * 1.2).normalized()
	pm.spread = 70.0
	pm.initial_velocity_min = 2.0
	pm.initial_velocity_max = 6.0
	pm.gravity = Vector3(0, -9.8, 0)
	pm.scale_min = 0.3
	pm.scale_max = 1.0
	pm.color_ramp = _ramp([[0.0, Color(drop_col, 0.95)], [1.0, Color(drop_col, 0.0)]], false)
	splash.process_material = pm
	splash.draw_pass_1 = _particle_quad(false, 0.9 if foam else 0.4)
	splash.amount = clampi(int(60.0 + lpm / 10.0), 60, 400)
	splash.lifetime = 1.0
	splash.emitting = false
	add_child(splash)
	tail.append(splash)
	var cloud := GPUParticles3D.new()
	cloud.position = end
	var cm := ParticleProcessMaterial.new()
	cm.direction = Vector3.UP
	cm.spread = 80.0
	cm.initial_velocity_min = 0.3
	cm.initial_velocity_max = 1.2
	cm.gravity = Vector3(0, 0.15, 0)
	cm.damping_min = 0.3
	cm.damping_max = 0.6
	cm.scale_min = 1.5
	cm.scale_max = 3.5
	cm.scale_curve = _curve([[0.0, 0.4], [1.0, 1.6]])
	cm.color_ramp = _ramp([[0.0, Color(drop_col, 0.0)], [0.2, Color(drop_col, 0.3)], [1.0, Color(drop_col, 0.0)]], false)
	cloud.process_material = cm
	cloud.draw_pass_1 = _particle_quad(false, 1.6)
	cloud.amount = clampi(int(16.0 + lpm / 60.0), 16, 60)
	cloud.lifetime = 2.5
	cloud.emitting = false
	add_child(cloud)
	tail.append(cloud)
	var delay := float(it.get("delay", 0.0))
	_anim.append({"node": mi, "kind": "reveal", "mat": mat, "delay": delay, "dur": clampf(total / 25.0, 0.6, 3.0),
		"tail": tail, "cycle": _msg_cycle})
	# the sounds: the jet at the nozzle and the water landing, louder with the flow
	var loud := clampf(linear_to_db(lpm / 1000.0), -12.0, 6.0)
	_loop_sound("monitor" if monitor else "water", pts[0], loud, 6.0 if monitor else 4.0, mi)
	_loop_sound("splash", end, loud - 3.0, 5.0, mi)
	var text := str(it.get("text", ""))
	if text != "":
		var top := pts[0]
		for p in pts:
			if p.y > top.y:
				top = p
		_label(text, top + Vector3(0, 1.5, 0), c, int(it.get("size", 30)))


## The water of a spray nozzle or a sprinkler (drops in a cone, a see-through cone and the mist below it), or the foam
## a chamber pours into a tank (slow white blobs), from a point along a direction, with its sound.
func _watercone(it: Dictionary) -> void:
	var at := SceneBuilder.vec(it.get("at", [0, 0, 0]))
	var d := SceneBuilder.dir(it.get("dir", [0, 0, -1]))
	var foam := bool(it.get("foam", false))
	var length := maxf(float(it.get("length", 2000)) * MM, 0.5)
	var half := deg_to_rad(clampf(float(it.get("angle", 50)) * 0.5, 2.0, 80.0))
	var col := Color(1, 1, 1) if foam else Color(0.85, 0.93, 1.0)
	var p := GPUParticles3D.new()
	p.position = at
	var pm := ParticleProcessMaterial.new()
	pm.direction = d
	pm.spread = rad_to_deg(half)
	var v := 1.5 if foam else sqrt(2.0 * 9.8 * length) + 3.0
	pm.initial_velocity_min = 0.6 * v
	pm.initial_velocity_max = v
	pm.gravity = Vector3(0, -3.0 if foam else -9.8, 0)
	pm.scale_min = 0.3
	pm.scale_max = 1.6 if foam else 0.9
	pm.color_ramp = _ramp([[0.0, Color(col, 0.9)], [1.0, Color(col, 0.1)]], false)
	p.process_material = pm
	p.draw_pass_1 = _particle_quad(false, 0.6 if foam else 0.25)
	p.amount = 80 if foam else 160
	p.lifetime = clampf(length / maxf(v, 0.5), 0.4, 2.0)
	p.preprocess = 1.0
	add_child(p)
	# the cone of the spray (or the pour of the foam), see-through, so that it shows from afar
	_part_cone(at, d.normalized(), length, maxf(length * tan(half), 0.2), _glow(col, 0.22))
	if not foam:
		var mist := GPUParticles3D.new()
		mist.position = at + d.normalized() * length
		var mm := ParticleProcessMaterial.new()
		mm.direction = Vector3.UP
		mm.spread = 90.0
		mm.initial_velocity_min = 0.2
		mm.initial_velocity_max = 0.8
		mm.gravity = Vector3(0, 0.1, 0)
		mm.scale_min = 1.0
		mm.scale_max = 2.2
		mm.color_ramp = _ramp([[0.0, Color(col, 0.0)], [0.3, Color(col, 0.25)], [1.0, Color(col, 0.0)]], false)
		mist.process_material = mm
		mist.draw_pass_1 = _particle_quad(false, 1.2)
		mist.amount = 14
		mist.lifetime = 2.0
		mist.preprocess = 1.0
		add_child(mist)
	if bool(it.get("sound", false)):
		_loop_sound("foam" if foam else "spray", at, -4.0, 3.0, p)
	_keep(at)

## A label in space, in its colour.
func _text_item(it: Dictionary) -> void:
	var at := SceneBuilder.vec(it.get("at", [0, 0, 0]))
	# a label whose text changes along the playback: one text for each equal step of "seconds"
	var frames: Array = it.get("frames", [])
	if not frames.is_empty():
		var nodes: Array = []
		for ft in frames:
			var first := get_child_count()
			_label(str(ft), at, _color(it, "#343a40"), int(it.get("size", 26)))
			for i in range(first, get_child_count()):
				nodes.append(get_child(i))
		_anim.append({"node": self, "kind": "texts", "nodes": nodes, "dur": maxf(1.0, float(it.get("seconds", 20.0))), "cycle": _msg_cycle})
		_keep(at)
		return
	var text := str(it.get("text", ""))
	if text == "":
		return
	_label(text, at, _color(it, "#343a40"), int(it.get("size", 26)))
	_keep(at)


## The legend of the colours, at the left side of the window: a title and a swatch with a line for each entry.
func _legend(lg: Dictionary) -> void:
	var entries: Array = lg.get("items", [])
	var lviews: Array = lg.get("views", [])
	var adds = lg.get("add", {})
	if entries.is_empty() and lviews.is_empty() and not (adds is Dictionary and not (adds.get("kinds", []) as Array).is_empty()):
		return
	var layer := CanvasLayer.new()
	layer.layer = 4
	# the labels of the plant keep out from under the legend
	layer.add_to_group("hud_layer")
	add_child(layer)
	var panel := PanelContainer.new()
	var style := StyleBoxFlat.new()
	style.bg_color = Color(1, 1, 1, 0.92)
	style.border_color = Color(0.3, 0.32, 0.35)
	style.set_border_width_all(1)
	style.set_corner_radius_all(6)
	style.content_margin_left = 10
	style.content_margin_right = 10
	style.content_margin_top = 8
	style.content_margin_bottom = 8
	panel.add_theme_stylebox_override("panel", style)
	# the buttons of the legend (the switch of the views) take the light look of the panels
	panel.theme = UiTheme.theme()
	var box := VBoxContainer.new()
	box.add_theme_constant_override("separation", 3)
	panel.add_child(box)
	# the views (the heat flux and the wall temperature): a switch at the top, and the title, entries and note of each
	if not lviews.is_empty():
		if lviews.size() > 1:
			var switch := HBoxContainer.new()
			switch.name = "hazard_views"
			switch.add_theme_constant_override("separation", 4)
			var group := ButtonGroup.new()
			for k in lviews.size():
				var b := Button.new()
				b.text = str((lviews[k] as Dictionary).get("name", ""))
				b.auto_translate_mode = Node.AUTO_TRANSLATE_MODE_DISABLED
				b.toggle_mode = true
				b.button_group = group
				b.button_pressed = k == 0
				b.focus_mode = Control.FOCUS_NONE
				b.pressed.connect(func(): set_surface_view(k))
				switch.add_child(b)
				_view_buttons.append(b)
			box.add_child(switch)
		for k in lviews.size():
			var part := VBoxContainer.new()
			part.add_theme_constant_override("separation", 3)
			part.visible = k == 0
			box.add_child(part)
			_legend_views[k] = part
			_legend_entries(part, str((lviews[k] as Dictionary).get("title", "")), (lviews[k] as Dictionary).get("items", []), str((lviews[k] as Dictionary).get("note", "")))
	else:
		_legend_entries(box, str(lg.get("title", "")), entries, "")
	_legend_tail(lg, box, layer, panel)


## The title, the colour entries and a note of a legend, in a box.
func _legend_entries(box: VBoxContainer, title_text: String, entries: Array, note: String) -> void:
	var head := Label.new()
	head.text = title_text
	head.auto_translate_mode = Node.AUTO_TRANSLATE_MODE_DISABLED
	head.add_theme_color_override("font_color", Color(0.1, 0.1, 0.12))
	head.add_theme_font_size_override("font_size", 15)
	if head.text != "":
		box.add_child(head)
	for e in entries:
		if not (e is Dictionary):
			continue
		var row := HBoxContainer.new()
		row.add_theme_constant_override("separation", 8)
		var sw := ColorRect.new()
		sw.color = Color.from_string(str(e.get("color", "#888888")), Color.GRAY)
		sw.custom_minimum_size = Vector2(22, 12)
		sw.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		row.add_child(sw)
		var l := Label.new()
		l.text = str(e.get("text", ""))
		l.auto_translate_mode = Node.AUTO_TRANSLATE_MODE_DISABLED
		l.add_theme_color_override("font_color", Color(0.12, 0.12, 0.14))
		l.add_theme_font_size_override("font_size", 13)
		row.add_child(l)
		box.add_child(row)
	if note != "":
		var nl := Label.new()
		nl.text = note
		nl.auto_translate_mode = Node.AUTO_TRANSLATE_MODE_DISABLED
		nl.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		nl.custom_minimum_size = Vector2(260, 0)
		nl.add_theme_color_override("font_color", Color(0.3, 0.32, 0.35))
		nl.add_theme_font_size_override("font_size", 12)
		box.add_child(nl)


## The rest of a legend: the kinds the user can add, and the panel in its place.
func _legend_tail(lg: Dictionary, box: VBoxContainer, layer: CanvasLayer, panel: PanelContainer) -> void:
	# the kinds the user can add with a click on the ground (the detectors of a fire and gas study): the texts come from DWSIM
	var add = lg.get("add", {})
	if add is Dictionary and add.get("kinds", []) is Array and not (add.get("kinds", []) as Array).is_empty():
		var sep := HSeparator.new()
		box.add_child(sep)
		var at := Label.new()
		at.text = str(add.get("title", ""))
		at.auto_translate_mode = Node.AUTO_TRANSLATE_MODE_DISABLED
		at.add_theme_color_override("font_color", Color(0.1, 0.1, 0.12))
		at.add_theme_font_size_override("font_size", 13)
		box.add_child(at)
		var row := HFlowContainer.new()
		row.name = "hazard_add"
		row.add_theme_constant_override("h_separation", 4)
		row.add_theme_constant_override("v_separation", 4)
		box.add_child(row)
		add_hint = str(add.get("hint", ""))
		add_surface = bool(add.get("surface", false))
		for k in add["kinds"]:
			if not (k is Dictionary):
				continue
			var b := Button.new()
			b.text = str(k.get("text", k.get("key", "")))
			b.auto_translate_mode = Node.AUTO_TRANSLATE_MODE_DISABLED
			b.focus_mode = Control.FOCUS_NONE
			b.toggle_mode = true
			# small chips: grey, and violet (the colour of the proposals) while the kind is being placed
			b.add_theme_font_size_override("font_size", 12)
			for st in [["normal", Color(0.91, 0.92, 0.94)], ["hover", Color(0.85, 0.87, 0.9)], ["pressed", Color(0.44, 0.28, 0.91)], ["hover_pressed", Color(0.4, 0.25, 0.85)]]:
				var sb := StyleBoxFlat.new()
				sb.bg_color = st[1]
				sb.set_corner_radius_all(4)
				sb.content_margin_left = 8
				sb.content_margin_right = 8
				sb.content_margin_top = 3
				sb.content_margin_bottom = 3
				b.add_theme_stylebox_override(st[0], sb)
			for fc in ["font_color", "font_hover_color"]:
				b.add_theme_color_override(fc, Color(0.12, 0.12, 0.14))
			for fc in ["font_pressed_color", "font_hover_pressed_color"]:
				b.add_theme_color_override(fc, Color.WHITE)
			var key := str(k.get("key", ""))
			b.toggled.connect(func(on):
				adding = key if on else ""
				for o in row.get_children():
					if o != b and o is Button:
						(o as Button).set_pressed_no_signal(false)
				if on and main != null and main.has_method("set_edit_mode") and not main.edit_mode:
					main.set_edit_mode(true)
				_add_status.visible = on)
			row.add_child(b)
		_add_status = Label.new()
		_add_status.text = add_hint
		_add_status.auto_translate_mode = Node.AUTO_TRANSLATE_MODE_DISABLED
		_add_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		_add_status.custom_minimum_size = Vector2(220, 0)
		_add_status.add_theme_color_override("font_color", Color(0.35, 0.2, 0.6))
		_add_status.add_theme_font_size_override("font_size", 12)
		_add_status.visible = false
		box.add_child(_add_status)
	panel.name = "hazard_legend"
	layer.add_child(panel)
	legend_panel = panel


## Stops placing: the add buttons of the legend come up again.
func stop_adding() -> void:
	adding = ""
	if legend_panel != null and is_instance_valid(legend_panel):
		var row = legend_panel.find_child("hazard_add", true, false)
		if row != null:
			for o in row.get_children():
				if o is Button:
					(o as Button).set_pressed_no_signal(false)
	if _add_status != null and is_instance_valid(_add_status):
		_add_status.visible = false


## A click on the ground while placing sends DWSIM "hazard.add" with the kind and the place, mm in the plant's frame;
## Esc or a right click stops placing. True when the event was the placing's.
func _handle_add(event: InputEvent) -> bool:
	if adding == "":
		return false
	if event is InputEventKey and (event as InputEventKey).pressed and (event as InputEventKey).keycode == KEY_ESCAPE:
		stop_adding()
		return true
	if event is InputEventMouseButton and (event as InputEventMouseButton).pressed:
		var mb := event as InputEventMouseButton
		if mb.button_index == MOUSE_BUTTON_RIGHT:
			stop_adding()
			return true
		if mb.button_index == MOUSE_BUTTON_LEFT and not mb.double_click:
			if add_surface:
				# the point of the item's surface under the pointer and the normal there, in DWSIM's frame (x east, y north, z up)
				var hit: Dictionary = main.measure.surface_hit(mb.position) if main.measure != null else {}
				if hit.is_empty():
					return true
				var hp: Vector3 = hit["position"]
				var hn: Vector3 = hit["normal"]
				last_add = {"type": "hazard.add", "kind": adding, "at": [snappedf(hp.x * 1000.0, 1.0), snappedf(-hp.z * 1000.0, 1.0), snappedf(hp.y * 1000.0, 1.0)],
					"normal": [snappedf(hn.x, 0.001), snappedf(-hn.z, 0.001), snappedf(hn.y, 0.001)]}
				if main.link != null:
					main.link.send(last_add)
				stop_adding()
				return true
			var g = _ground(mb.position)
			if g == null:
				return true
			var b: Vector3 = g
			last_add = {"type": "hazard.add", "kind": adding, "at": [snappedf(b.x * 1000.0, 1.0), snappedf(-b.z * 1000.0, 1.0), 0.0]}
			if main.link != null:
				main.link.send(last_add)
			stop_adding()
			return true
	return false


# --- the flame of a flare -----------------------------------------------------------------------

var _puff_tex: ImageTexture


## A soft puff with torn edges: a radial fall-off broken by noise, so that many of them overlap into
## a flame (or a smoke plume) and not into a row of discs.
func _puff() -> ImageTexture:
	if _puff_tex != null:
		return _puff_tex
	var n := 96
	var noise := FastNoiseLite.new()
	noise.seed = 7
	noise.frequency = 0.06
	noise.fractal_octaves = 4
	var img := Image.create_empty(n, n, false, Image.FORMAT_RGBA8)
	for j in n:
		for i in n:
			var dx := (float(i) + 0.5) / float(n) * 2.0 - 1.0
			var dy := (float(j) + 0.5) / float(n) * 2.0 - 1.0
			var r := sqrt(dx * dx + dy * dy)
			var torn := 0.75 + 0.45 * noise.get_noise_2d(float(i), float(j))
			var a := clampf((1.0 - r * 1.15) * torn * 1.6, 0.0, 1.0)
			a = a * a * (3.0 - 2.0 * a)
			img.set_pixel(i, j, Color(1, 1, 1, a))
	_puff_tex = ImageTexture.create_from_image(img)
	return _puff_tex


func _particle_quad(additive: bool, size: float) -> QuadMesh:
	var q := QuadMesh.new()
	q.size = Vector2.ONE * size
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.blend_mode = BaseMaterial3D.BLEND_MODE_ADD if additive else BaseMaterial3D.BLEND_MODE_MIX
	m.billboard_mode = BaseMaterial3D.BILLBOARD_PARTICLES
	m.billboard_keep_scale = true
	m.vertex_color_use_as_albedo = true
	m.albedo_texture = _puff()
	m.depth_draw_mode = BaseMaterial3D.DEPTH_DRAW_DISABLED
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	q.material = m
	return q


static func _ramp(stops: Array, hdr: bool) -> GradientTexture1D:
	var g := Gradient.new()
	g.offsets = PackedFloat32Array()
	g.colors = PackedColorArray()
	for s in stops:
		g.add_point(float(s[0]), s[1])
	var t := GradientTexture1D.new()
	t.use_hdr = hdr
	t.gradient = g
	return t


static func _curve(points: Array) -> CurveTexture:
	var c := Curve.new()
	for p in points:
		c.add_point(Vector2(float(p[0]), float(p[1])))
	var t := CurveTexture.new()
	t.curve = c
	return t


## One layer of the flame: particles leave the tip straight up and the wind bends them, so that after
## the given part of their life they reach the end of the flame axis (the Figure 10 extents).
## With straight, the particles fly along the axis itself (a jet fire, the tilted flame of a pool fire),
## and with a disc radius they leave the whole of a disc (the surface of a pool).
func _flame_layer(tip: Vector3, run: Vector3, rise: float, life: float, reach: float, size: float, amount: int,
		colors: GradientTexture1D, grow: CurveTexture, additive: bool, spread: float, straight := false, disc := 0.0) -> GPUParticles3D:
	var t := life * reach
	var p := GPUParticles3D.new()
	p.position = tip
	var pm := ParticleProcessMaterial.new()
	if disc > 0.0:
		pm.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_RING
		pm.emission_ring_axis = Vector3.UP
		pm.emission_ring_radius = disc
		pm.emission_ring_inner_radius = 0.0
		pm.emission_ring_height = 0.1
	else:
		pm.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_SPHERE
		pm.emission_sphere_radius = maxf(size * 0.15, 0.1)
	pm.spread = spread
	if straight:
		var axis := run + Vector3(0, rise, 0)
		pm.direction = axis.normalized()
		pm.initial_velocity_min = axis.length() / t * 0.85
		pm.initial_velocity_max = axis.length() / t * 1.15
		pm.gravity = Vector3.ZERO
	else:
		pm.direction = Vector3.UP
		var v0 := maxf(rise, 0.3 * run.length()) / t
		pm.initial_velocity_min = v0 * 0.85
		pm.initial_velocity_max = v0 * 1.15
		# the horizontal pull of the wind, and the vertical slowing that keeps the end at the flame's height
		var acc_h := run * (2.0 / (t * t))
		var acc_v := 2.0 * (rise - v0 * t) / (t * t)
		pm.gravity = acc_h + Vector3(0, acc_v, 0)
	# a little turbulence tears the edges; more of it would brake the particles short of the flame's end
	pm.turbulence_enabled = true
	pm.turbulence_noise_strength = 1.0
	pm.turbulence_noise_scale = 4.0
	pm.turbulence_influence_min = 0.004
	pm.turbulence_influence_max = 0.015
	pm.angle_min = -180.0
	pm.angle_max = 180.0
	pm.angular_velocity_min = -40.0
	pm.angular_velocity_max = 40.0
	pm.scale_min = 0.8
	pm.scale_max = 1.2
	pm.scale_curve = grow
	pm.color_ramp = colors
	p.process_material = pm
	p.draw_pass_1 = _particle_quad(additive, size)
	p.amount = amount
	p.lifetime = life
	p.preprocess = life * 2.0
	p.fixed_fps = 30
	var ext := run.length() + absf(rise) + size * 3.0
	p.visibility_aabb = AABB(Vector3(-ext, -size * 2.0, -ext), Vector3(2.0 * ext, 2.0 * ext, 2.0 * ext))
	p.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	return p


## The flame of a flare from its tip (a) to the end of its axis (b): a white-hot core near the tip,
## the yellow and orange body that the wind bends, a dark red rim at the end, a thin smoke that drifts
## off with the wind, and the light of the flame on the plant.
func _flare_flame(it: Dictionary) -> void:
	var a := SceneBuilder.vec(it.get("a", [0, 0, 0]))
	var b := SceneBuilder.vec(it.get("b", [0, 0, 1000]))
	var axis := b - a
	var length := axis.length()
	if length < 0.5:
		return
	var run := Vector3(axis.x, 0, axis.z)
	var rise := axis.y
	var width := maxf(float(it.get("w", 0)) * MM, 0.08 * length)
	# the body: yellow at the tip, orange, then a dark red that fades
	var body := _ramp([
		[0.0, Color(1.0, 0.7, 0.2, 0.0)],
		[0.05, Color(1.0, 0.68, 0.16, 0.8)],
		[0.3, Color(1.0, 0.42, 0.04, 0.75)],
		[0.62, Color(0.82, 0.16, 0.02, 0.55)],
		[1.0, Color(0.3, 0.07, 0.03, 0.0)]], false)
	add_child(_flame_layer(a, run, rise, 1.4, 0.8, width, clampi(int(length * 9.0), 160, 700), body,
		_curve([[0.0, 0.3], [0.3, 1.0], [1.0, 0.75]]), false, 5.0))
	# the core: hot and bright (it blooms), short and narrow
	var core := _ramp([
		[0.0, Color(2.2, 1.7, 0.8, 0.0)],
		[0.08, Color(2.0, 1.5, 0.6, 0.7)],
		[0.5, Color(1.6, 0.8, 0.2, 0.45)],
		[1.0, Color(0.8, 0.25, 0.05, 0.0)]], true)
	add_child(_flame_layer(a, run * 0.55, rise * 0.55, 0.9, 0.9, width * 0.55, clampi(int(length * 3.0), 60, 200), core,
		_curve([[0.0, 0.5], [0.4, 1.0], [1.0, 0.4]]), true, 4.0))
	# the smoke: thin and grey, from the end of the flame, along the wind
	var smoke := _ramp([
		[0.0, Color(0.32, 0.31, 0.3, 0.0)],
		[0.15, Color(0.32, 0.31, 0.3, 0.32)],
		[1.0, Color(0.55, 0.55, 0.56, 0.0)]], false)
	var drift := run.normalized() * length * 0.8 if run.length() > 0.1 else Vector3(length * 0.3, 0, 0)
	add_child(_flame_layer(b - Vector3(0, length * 0.05, 0), drift, length * 0.5, 7.0, 1.0, width * 1.4, 70, smoke,
		_curve([[0.0, 0.5], [1.0, 2.2]]), false, 20.0))
	# the light of the flame
	var light := OmniLight3D.new()
	light.position = a + axis * 0.45
	light.light_color = Color(1.0, 0.6, 0.25)
	light.light_energy = clampf(length / 5.0, 3.0, 24.0)
	light.omni_range = length * 3.0
	light.omni_attenuation = 1.2
	add_child(light)
	_anim.append({"node": light, "kind": "glow", "energy": light.light_energy})
	_keep(a)
	_keep(b + Vector3(0, width, 0))
	kinds.append("flare")


# --- moving the stack ---------------------------------------------------------------------------

## The mouse on the movable stack: a press on it starts a drag, the whole effect follows the ground
## under the cursor on a 1 m grid (the field moves with its stack), and the release sends DWSIM the
## new base ("hazard.move"), which works the field out again for the new place. True when the event
## was the drag's.
func handle(event: InputEvent) -> bool:
	if main == null:
		return false
	if _handle_add(event):
		return true
	if _handle_detector(event):
		return true
	if _movable_id == "":
		return false
	if event is InputEventMouseButton and (event as InputEventMouseButton).button_index == MOUSE_BUTTON_LEFT:
		var mb := event as InputEventMouseButton
		if mb.pressed and not mb.double_click:
			if not _hits_stack(mb.position):
				return false
			var g = _ground(mb.position)
			if g == null:
				return false
			_dragging = true
			_drag_anchor = g
			_drag_offset = Vector3.ZERO
			_press_screen = mb.position
			return true
		if not mb.pressed and _dragging:
			_dragging = false
			if _drag_offset.length() >= 0.5:
				var b := _movable_base + _drag_offset
				# back to the DWSIM frame (mm): Godot x is east, Godot -z is north
				last_move = {"type": "hazard.move", "id": _movable_id, "at": [snappedf(b.x * 1000.0, 1.0), snappedf(-b.z * 1000.0, 1.0), 0.0]}
				if main.link != null:
					main.link.send(last_move)
			return true
	if event is InputEventMouseMotion and _dragging:
		var g = _ground((event as InputEventMouseMotion).position)
		if g != null:
			var d: Vector3 = g - _drag_anchor
			_drag_offset = Vector3(snappedf(d.x, 1.0), 0.0, snappedf(d.z, 1.0))
			position = _drag_offset
		return true
	return false


## Whether the ray under the cursor meets one of the stack's parts.
func _hits_stack(screen: Vector2) -> bool:
	var cam: Camera3D = main.rig.camera
	var from := cam.project_ray_origin(screen)
	var dirv := cam.project_ray_normal(screen)
	for part in _movable_parts:
		if not is_instance_valid(part):
			continue
		var meshes: Array = part.find_children("*", "MeshInstance3D", true, false)
		if part is MeshInstance3D:
			meshes.append(part)
		for mi in meshes:
			var box: AABB = mi.global_transform * mi.get_aabb()
			# a thin riser is hard to hit: a little margin around it
			box = box.grow(0.8)
			if box.intersects_ray(from, dirv) != null:
				return true
	return false


## The point of the ground under the cursor (Godot frame), or null.
func _ground(screen: Vector2):
	var cam: Camera3D = main.rig.camera
	return Plane(Vector3.UP, 0.0).intersects_ray(cam.project_ray_origin(screen), cam.project_ray_normal(screen))


## A basis whose Y axis points along d.
static func _along(d: Vector3) -> Basis:
	var y := d.normalized()
	var helper := Vector3.FORWARD if absf(y.dot(Vector3.UP)) > 0.95 else Vector3.UP
	var x := helper.cross(y).normalized()
	var z := x.cross(y).normalized()
	return Basis(x, y, z)


# --- animation ---------------------------------------------------------------------------------

func _process(_delta: float) -> void:
	_update_sounds()
	if playing:
		_clock += _delta * speed
		if not loop and _period > 0.0 and _clock >= _period:
			_clock = _period
			_set_playing(false)
	_update_play_bar()
	if _anim.is_empty():
		return
	var animate: bool = main.animate if main != null else true
	var t := _clock
	for a in _anim:
		var node: Node3D = a["node"]
		if not is_instance_valid(node):
			continue
		match a["kind"]:
			"delay":
				var cyc := float(a["cycle"])
				var tt := fmod(t, cyc) if cyc > 0.0 else t
				var shown := (tt >= float(a["delay"])) if animate else true
				for n in a["nodes"]:
					if is_instance_valid(n):
						n.visible = shown
			"frames":
				# the value of the whole surface at this moment of the run, in the view the legend shows
				var vws: Array = a["views"]
				var fr: Array = (vws[surface_view] as Dictionary).get("frames", []) if surface_view < vws.size() else []
				var fmat := a["mat"] as ShaderMaterial
				if fr.is_empty():
					fmat.set_shader_parameter("use_frame", false)
				else:
					var cyc_f := float(a["cycle"])
					var tf := fmod(t, cyc_f) if cyc_f > 0.0 else t
					var kf := clampf(tf / float(a["dur"]), 0.0, 1.0) if animate else 1.0
					var xf := kf * float(fr.size() - 1)
					var i0 := mini(int(xf), fr.size() - 1)
					var i1 := mini(i0 + 1, fr.size() - 1)
					fmat.set_shader_parameter("use_frame", true)
					fmat.set_shader_parameter("frame_value", lerpf(float(fr[i0]), float(fr[i1]), xf - float(i0)))
			"texts":
				# the label of this step of the run
				var cyc_x := float(a["cycle"])
				var tx := fmod(t, cyc_x) if cyc_x > 0.0 else t
				var nodes_x: Array = a["nodes"]
				var kx := clampf(tx / float(a["dur"]), 0.0, 1.0) if animate else 1.0
				var ix := mini(int(kx * float(nodes_x.size())), nodes_x.size() - 1)
				for j in nodes_x.size():
					if is_instance_valid(nodes_x[j]):
						(nodes_x[j] as Node3D).visible = j == ix
			"reveal":
				# a jet runs out from its nozzle along its path in "dur" seconds once its delay has passed
				var cyc_r := float(a["cycle"])
				var tr := fmod(t, cyc_r) if cyc_r > 0.0 else t
				var kr := clampf((tr - float(a["delay"])) / float(a["dur"]), 0.0, 1.0) if animate else 1.0
				(a["mat"] as ShaderMaterial).set_shader_parameter("reveal", kr)
				for sp in a["tail"]:
					if is_instance_valid(sp):
						(sp as GPUParticles3D).emitting = kr >= 1.0
			"spread":
				# the cloud grows from the leak to its extent in "grow" seconds, holds, and starts again
				var grow := float(a["grow"])
				var k := fmod(t, grow + float(a["hold"])) / grow if animate else 1.0
				var e := clampf(k, 0.0, 1.0)
				e = 1.0 - pow(1.0 - e, 2.0)
				node.scale = Vector3.ONE * maxf(0.03, e)
			"flicker":
				var s := 1.0 + (0.05 * sin(t * 9.0) * sin(t * 4.1) if animate else 0.0)
				node.basis = (a["base"] as Basis).scaled(Vector3(s, 1.0 / s, s))
			"glow":
				(node as OmniLight3D).light_energy = float(a["energy"]) * (0.85 + 0.15 * sin(t * 13.0) * sin(t * 7.3) if animate else 1.0)
			"fireball":
				# grows in a fifth of its life, rises, and fades; then again after a pause
				var life := float(a["t"])
				# it starts grown, so that a still picture shows it whole
				var k := fmod(t + 0.4 * life, life + 2.0) / life if animate else 0.6
				var grow := clampf(k / 0.2, 0.15, 1.0)
				node.scale = Vector3.ONE * grow
				node.position = (a["at"] as Vector3) + Vector3(0, 0.3 * (a["at"] as Vector3).y * clampf(k, 0.0, 1.0), 0)
				node.visible = k <= 1.0
			"puff":
				var cs: PackedVector3Array = a["centres"]
				var ws: PackedFloat32Array = a["widths"]
				var hs: PackedFloat32Array = a["heights"]
				var k := fmod(t / 8.0, 1.0) if animate else 0.5
				var f := k * float(cs.size() - 1)
				var i := mini(int(f), cs.size() - 2)
				var u := f - float(i)
				node.position = cs[i].lerp(cs[i + 1], u)
				var w := lerpf(ws[i], ws[i + 1], u)
				var h := lerpf(hs[i], hs[i + 1], u)
				node.scale = Vector3(maxf(0.05, w), maxf(0.05, h), maxf(0.05, w))
			"blast":
				var k := fmod(t / 2.5, 1.0) if animate else 0.7
				var r := float(a["r"]) * clampf(k, 0.02, 1.0)
				node.scale = Vector3(r, 2.0 * r * 0.35, r)
				(a["mat"] as StandardMaterial3D).albedo_color.a = 0.35 * (1.0 - k)

# --- the playback ------------------------------------------------------------------------------

## The length of one run of the effect's animation, s: the cycle of the message (the sequence of an escalation), or the
## longest period of its animations (a fireball's life and pause, a cloud's growth and hold, a puff, a blast).
func _animation_length(cycle: float) -> float:
	var length := cycle
	for a in _anim:
		match str(a["kind"]):
			"delay":
				length = maxf(length, float(a["cycle"]) if float(a["cycle"]) > 0.0 else float(a["delay"]) + 4.0)
			"spread":
				length = maxf(length, float(a["grow"]) + float(a["hold"]))
			"reveal":
				length = maxf(length, float(a["delay"]) + float(a["dur"]) + 4.0)
			"frames", "texts":
				length = maxf(length, float(a["dur"]) + 2.0)
			"fireball":
				length = maxf(length, float(a["t"]) + 2.0)
			"puff":
				length = maxf(length, 8.0)
			"blast":
				length = maxf(length, 2.5)
	return length


## The bar of the playback at the bottom of the window: start again, play or pause, the time line to drag, the time,
## the speed and whether the animation starts again at its end.
func _show_play_bar() -> void:
	if play_bar == null:
		play_bar = PanelContainer.new()
		play_bar.name = "hazard_playback"
		play_bar.add_theme_stylebox_override("panel", main._panel_style())
		main._glass(play_bar, 0.0)
		var row := HBoxContainer.new()
		row.add_theme_constant_override("separation", 8)
		play_bar.add_child(row)
		var restart := Button.new()
		restart.text = "Restart"
		restart.icon = UiTheme.icon("arrow-back-up")
		restart.add_theme_constant_override("icon_max_width", UiTheme.BUTTON_ICON)
		restart.focus_mode = Control.FOCUS_NONE
		restart.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		restart.pressed.connect(func(): seek(0.0))
		row.add_child(restart)
		_play_button = Button.new()
		_play_button.focus_mode = Control.FOCUS_NONE
		_play_button.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		_play_button.pressed.connect(func(): _set_playing(not playing))
		_play_button.add_theme_constant_override("icon_max_width", UiTheme.BUTTON_ICON)
		row.add_child(_play_button)
		_time_slider = HSlider.new()
		_time_slider.name = "hazard_time"
		_time_slider.custom_minimum_size = Vector2(360, 0)
		_time_slider.step = 0.05
		_time_slider.focus_mode = Control.FOCUS_NONE
		_time_slider.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		_time_slider.value_changed.connect(func(v): if not _setting_slider: seek(v))
		row.add_child(_time_slider)
		_time_label = Label.new()
		_time_label.auto_translate_mode = Node.AUTO_TRANSLATE_MODE_DISABLED
		_time_label.add_theme_color_override("font_color", Color(0.11, 0.15, 0.2))
		_time_label.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		row.add_child(_time_label)
		var pace := OptionButton.new()
		pace.focus_mode = Control.FOCUS_NONE
		pace.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		pace.auto_translate_mode = Node.AUTO_TRANSLATE_MODE_DISABLED
		for v in SPEEDS:
			pace.add_item(("%sx" % str(v)).replace(".0x", "x"))
		pace.select(SPEEDS.find(1.0))
		pace.item_selected.connect(func(i): speed = SPEEDS[i]; _particles_speed())
		row.add_child(pace)
		_loop_check = CheckBox.new()
		_loop_check.text = "Loop"
		_loop_check.button_pressed = loop
		_loop_check.focus_mode = Control.FOCUS_NONE
		_loop_check.size_flags_vertical = Control.SIZE_SHRINK_CENTER
		_loop_check.toggled.connect(func(on): loop = on)
		row.add_child(_loop_check)
		main.hud.add_child(play_bar)
	_time_slider.max_value = _period
	# the time keeps one width while it runs: that of the longest it can read
	var font := _time_label.get_theme_font("font")
	var widest := "%.1f s / %.1f s" % [_period, _period]
	_time_label.custom_minimum_size.x = ceilf(font.get_string_size(widest.replace("1", "8"), HORIZONTAL_ALIGNMENT_LEFT, -1, _time_label.get_theme_font_size("font_size")).x) + 2.0
	play_bar.visible = true
	_set_playing(true)


## Plays or pauses the animation; at the end of a run that doesn't loop, play starts it again.
func _set_playing(on: bool) -> void:
	if on and not loop and _period > 0.0 and _clock >= _period - 0.01:
		_clock = 0.0
	playing = on
	if _play_button != null:
		_play_button.text = tr("Pause") if playing else tr("Play")
		_play_button.icon = UiTheme.icon("player-stop" if playing else "player-play")
	_particles_speed()


## Moves the animation to a time, s.
func seek(t: float) -> void:
	_clock = clampf(t, 0.0, _period if _period > 0.0 else t)
	_update_play_bar()


## The particles of the flames, the sprays and the smoke follow the playback: they stop while it is paused.
func _particles_speed() -> void:
	for n in find_children("*", "GPUParticles3D", true, false):
		(n as GPUParticles3D).speed_scale = speed if playing else 0.0
	for n in find_children("*", "CPUParticles3D", true, false):
		(n as CPUParticles3D).speed_scale = speed if playing else 0.0


func _update_play_bar() -> void:
	if play_bar == null or not play_bar.visible or _period <= 0.0:
		return
	var t := fmod(_clock, _period) if loop else minf(_clock, _period)
	_setting_slider = true
	_time_slider.value = t
	_setting_slider = false
	_time_label.text = "%.1f s / %.1f s" % [t, _period]


# --- the detectors of a fire and gas study ---------------------------------------------------------

## The detectors the user can drag: id -> {"node": the node of its parts, "base": its foot on the ground (Godot frame)}.
var _detectors := {}
## The detector being dragged, "" when none, and the surface under the pointer while a release point is dragged.
var _drag_id := ""
var _drag_hit := {}


## A fixed detector of a fire and gas study ("detector", type "gas", "toxic", "path" or "flame"): a point detector
## on its post with the sphere of the reference cloud it sees ("r", mm), an open path as its two heads and the beam to
## "end", a flame detector as its head with the cone it sees ("az" and "el" in degrees in DWSIM's frame, "cone" the
## full angle, "range" in m, drawn up to 12 m). Type "point" is a marker of its own without a post (a thickness point
## of an integrity study, on its line or shell). With "movable" and an "id", the user drags it along the ground and the
## window sends "hazard.move" with the id and the new foot.
func _detector(it: Dictionary) -> void:
	var first := get_child_count()
	var at := SceneBuilder.vec(it.get("at", [0, 0, 0]))
	var foot := Vector3(at.x, 0.0, at.z)
	var c := _color(it, "#1971c2")
	var body := _steel(c, 0.2)
	var post := _steel(Color(0.45, 0.47, 0.5), 0.6)
	var type := str(it.get("type", "gas"))
	if type != "point" and type != "leak":
		_cylinder(foot, at, 0.035, post, 8)
	match type:
		"point":
			_part_sphere(at, 0.14, body)
		"leak":
			# a release point on the surface of an item, with an arrow along the direction its jet leaves in
			_part_sphere(at, 0.22, body)
			var dv: Array = it.get("dir", [0, 0, 1])
			var dj := SceneBuilder.g(Vector3(float(dv[0]), float(dv[1]), float(dv[2]))).normalized()
			if dj.length() < 0.5:
				dj = Vector3.UP
			_cylinder(at, at + dj * 1.6, 0.05, _glow(c, 0.9), 8)
			_part_cone(at + dj * 1.6, dj, 0.55, 0.2, _glow(c, 0.9))
		"path":
			var end := SceneBuilder.vec(it.get("end", it.get("at", [0, 0, 0])))
			_cylinder(Vector3(end.x, 0.0, end.z), end, 0.035, post, 8)
			_part_box(at, Vector3(0.3, 0.25, 0.3), body)
			_part_box(end, Vector3(0.3, 0.25, 0.3), body)
			_cylinder(at, end, 0.03, _glow(c, 0.75), 8)
			_keep(end)
		"flame":
			_part_box(at, Vector3(0.28, 0.25, 0.32), body)
			var az := deg_to_rad(float(it.get("az", 0.0)))
			var el := deg_to_rad(float(it.get("el", 0.0)))
			# DWSIM's frame has x east, y north and z up; Godot has x east, y up and -z north
			var d := Vector3(cos(el) * cos(az), sin(el), -cos(el) * sin(az)).normalized()
			# the cone is drawn faint and at most 12 m long, so that several of them don't hide the plant
			var length := clampf(float(it.get("range", 10.0)), 1.0, 12.0)
			var half := deg_to_rad(clampf(float(it.get("cone", 90.0)), 1.0, 170.0) / 2.0)
			_part_cone(at, d, length, length * tan(half), _glow(c, 0.05))
		_:
			_cylinder(at + Vector3(0, -0.13, 0), at + Vector3(0, 0.13, 0), 0.1, body, 12)
			var r := float(it.get("r", 0.0)) * MM
			if r > 0.05:
				_part_sphere(at, r, _glow(c, 0.1))
	var text := str(it.get("text", ""))
	if text != "":
		_label(text, at + Vector3(0, 0.9, 0), c, 22)
	_keep(at)
	_keep(foot)
	var parts: Array = []
	for i in range(first, get_child_count()):
		parts.append(get_child(i))
	var holder := Node3D.new()
	holder.name = "detector_" + str(it.get("id", first))
	add_child(holder)
	for p in parts:
		p.reparent(holder)
	var id := str(it.get("id", ""))
	if bool(it.get("movable", false)) and id != "":
		# "surface": the item moves over the surfaces of the plant (a release point), not along the ground
		var on_surface := bool(it.get("surface", false))
		_detectors[id] = {"node": holder, "base": at if on_surface else foot, "surface": on_surface}


func _part_box(at: Vector3, size: Vector3, mat: Material) -> void:
	var mi := MeshInstance3D.new()
	var b := BoxMesh.new()
	b.size = size
	mi.mesh = b
	mi.material_override = mat
	mi.position = at
	add_child(mi)


func _part_sphere(at: Vector3, r: float, mat: Material) -> void:
	var mi := MeshInstance3D.new()
	var sm := SphereMesh.new()
	sm.radius = r
	sm.height = 2.0 * r
	sm.radial_segments = 24
	sm.rings = 12
	mi.mesh = sm
	mi.material_override = mat
	mi.position = at
	add_child(mi)


## A cone with its apex at a point, its axis along d and its base the given radius at the given length.
func _part_cone(apex: Vector3, d: Vector3, length: float, radius: float, mat: Material) -> void:
	var mi := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.top_radius = 0.0
	cm.bottom_radius = radius
	cm.height = length
	cm.radial_segments = 32
	cm.rings = 1
	mi.mesh = cm
	mi.material_override = mat
	# the cylinder's top (+Y) is the apex: +Y points back from the base to the apex
	mi.basis = _along(-d)
	mi.position = apex + d * length / 2.0
	add_child(mi)


## A see-through colour that light doesn't shade, seen from both sides.
static func _glow(c: Color, alpha: float) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	m.no_depth_test = false
	var cc := c
	cc.a = alpha
	m.albedo_color = cc
	return m


## The detector under the cursor (by the boxes of its solid parts), or "".
func _detector_at(screen: Vector2) -> String:
	var cam: Camera3D = main.rig.camera
	var from := cam.project_ray_origin(screen)
	var dirv := cam.project_ray_normal(screen)
	var best := ""
	var best_d := INF
	for id in _detectors.keys():
		var node: Node3D = _detectors[id]["node"]
		if not is_instance_valid(node):
			continue
		for mi in node.find_children("*", "MeshInstance3D", true, false):
			var mat = (mi as MeshInstance3D).material_override
			# the sphere and the cone are only what the detector sees: they aren't picked
			if mat is StandardMaterial3D and (mat as StandardMaterial3D).transparency != BaseMaterial3D.TRANSPARENCY_DISABLED:
				continue
			var box: AABB = (mi as MeshInstance3D).global_transform * (mi as MeshInstance3D).get_aabb()
			var hit = box.grow(0.4).intersects_ray(from, dirv)
			if hit != null and from.distance_to(hit) < best_d:
				best_d = from.distance_to(hit)
				best = str(id)
	return best


## A press on a detector starts its drag on a 0.5 m grid; the release sends "hazard.move" with its new foot (mm).
func _handle_detector(event: InputEvent) -> bool:
	if _detectors.is_empty():
		return false
	if event is InputEventMouseButton and (event as InputEventMouseButton).button_index == MOUSE_BUTTON_LEFT:
		var mb := event as InputEventMouseButton
		if mb.pressed and not mb.double_click:
			var id := _detector_at(mb.position)
			if id == "":
				return false
			var g = _ground(mb.position)
			if g == null:
				return false
			_drag_id = id
			_drag_anchor = g
			_drag_offset = Vector3.ZERO
			_drag_hit = {}
			_press_screen = mb.position
			return true
		if not mb.pressed and _drag_id != "":
			var id := _drag_id
			_drag_id = ""
			if bool(_detectors[id].get("surface", false)):
				# a release point: its new place on the surface and the normal there, in DWSIM's frame (x east, y north, z up)
				if not _drag_hit.is_empty() and _drag_offset.length() >= 0.05:
					var hp: Vector3 = _drag_hit["position"]
					var hn: Vector3 = _drag_hit["normal"]
					last_move = {"type": "hazard.move", "id": id, "at": [snappedf(hp.x * 1000.0, 1.0), snappedf(-hp.z * 1000.0, 1.0), snappedf(hp.y * 1000.0, 1.0)],
						"normal": [snappedf(hn.x, 0.001), snappedf(-hn.z, 0.001), snappedf(hn.y, 0.001)]}
					if main.link != null:
						main.link.send(last_move)
				return true
			if _drag_offset.length() >= 0.25:
				var b: Vector3 = _detectors[id]["base"] + _drag_offset
				last_move = {"type": "hazard.move", "id": id, "at": [snappedf(b.x * 1000.0, 1.0), snappedf(-b.z * 1000.0, 1.0), 0.0]}
				if main.link != null:
					main.link.send(last_move)
			return true
	if event is InputEventMouseMotion and _drag_id != "" and bool(_detectors[_drag_id].get("surface", false)):
		var hit: Dictionary = main.measure.surface_hit((event as InputEventMouseMotion).position) if main.measure != null else {}
		if not hit.is_empty():
			_drag_hit = hit
			_drag_offset = (hit["position"] as Vector3) - (_detectors[_drag_id]["base"] as Vector3)
			var node: Node3D = _detectors[_drag_id]["node"]
			if is_instance_valid(node):
				node.position = _drag_offset
		return true
	if event is InputEventMouseMotion and _drag_id != "":
		var g = _ground((event as InputEventMouseMotion).position)
		if g != null:
			var d: Vector3 = g - _drag_anchor
			_drag_offset = Vector3(snappedf(d.x, 0.5), 0.0, snappedf(d.z, 0.5))
			var node: Node3D = _detectors[_drag_id]["node"]
			if is_instance_valid(node):
				node.position = _drag_offset
		return true
	return false


# --- the sounds of fires and water (no recordings) -----------------------------------------------

## The volume the user set for the plant's sounds (0 with the sound off).
func _gain() -> float:
	var env = main.surroundings if main != null else null
	if env == null:
		return 1.0
	return float(env.volume) if bool(env.sound_on) else 0.0


## A looping sound at a place of the effect, heard louder near it: it plays while the node it belongs to shows (a jet
## after its delay) and the playback runs, at the user's volume.
func _loop_sound(kind: String, at: Vector3, db: float, unit: float, node: Node3D = null) -> void:
	var p := AudioStreamPlayer3D.new()
	p.stream = _sound(kind)
	p.unit_size = unit
	p.max_distance = unit * 25.0
	p.position = at
	p.attenuation_model = AudioStreamPlayer3D.ATTENUATION_INVERSE_DISTANCE
	add_child(p)
	_loops.append({"p": p, "db": db, "node": node})


## Starts, stops and sets the volume of the looping sounds, once a frame.
func _update_sounds() -> void:
	if _loops.is_empty():
		return
	var g := _gain()
	for e in _loops:
		var p: AudioStreamPlayer3D = e["p"]
		if not is_instance_valid(p):
			continue
		var n = e["node"]
		var shown: bool = n == null or (is_instance_valid(n) and (n as Node3D).is_visible_in_tree())
		var want := shown and playing and g > 0.01
		if want and not p.playing:
			p.play(randf() * 1.5)
		elif not want and p.playing:
			p.stop()
		p.volume_db = float(e["db"]) + linear_to_db(maxf(g, 0.001))


## The sound of a kind, made once.
static func _sound(kind: String) -> AudioStreamWAV:
	if not _snd.has(kind):
		match kind:
			"fire":
				_snd[kind] = _fire_sound(false)
			"jetfire":
				_snd[kind] = _fire_sound(true)
			"water":
				_snd[kind] = _water_sound(false)
			"monitor":
				_snd[kind] = _water_sound(true)
			"splash":
				_snd[kind] = _splash_sound()
			"spray":
				_snd[kind] = _spray_sound(false)
			"foam":
				_snd[kind] = _spray_sound(true)
	return _snd[kind]


## Samples that join at the ends without a click: the last part fades into the first.
static func _seamless(s: PackedFloat32Array, fade: int) -> PackedFloat32Array:
	var n := s.size() - fade
	var out := PackedFloat32Array()
	out.resize(n)
	for i in n:
		out[i] = s[i]
	for i in fade:
		var k := float(i) / float(fade)
		out[i] = s[n + i] * (1.0 - k) + s[i] * k
	var peak := 0.0
	for v in out:
		peak = maxf(peak, absf(v))
	if peak > 0.0:
		for i in n:
			out[i] = out[i] / peak * 0.85
	return out


## A fire: the low roar of the flame breathing, with the cracks and pops of a burning pool; a jet fire roars higher and
## steadier, like a torch. Three seconds that loop.
static func _fire_sound(jet: bool) -> AudioStreamWAV:
	var rate := 22050
	var fade := 2205
	var n := rate * 3 + fade
	var s := PackedFloat32Array()
	s.resize(n)
	var rng := RandomNumberGenerator.new()
	rng.seed = 71 if jet else 70
	var low := 0.0
	var mid := 0.0
	var crack := 0.0
	var hp := 0.0
	for i in n:
		var t := float(i) / rate
		var w := rng.randf_range(-1.0, 1.0)
		low = 0.985 * low + 0.015 * w
		mid = 0.8 * mid + 0.2 * w
		var breath := 0.75 + 0.25 * sin(TAU * 0.7 * t) * sin(TAU * 0.31 * t + 1.0)
		var v: float
		if jet:
			v = (2.2 * low + 0.55 * mid) * (0.9 + 0.1 * sin(TAU * 6.0 * t))
		else:
			if rng.randf() < 0.0009:
				crack = rng.randf_range(0.4, 1.0)
			crack *= 0.93
			hp = w - mid
			v = 2.6 * low * breath + 0.25 * mid * breath + crack * hp
		s[i] = v
	return PlantLife._wav(_seamless(s, fade), rate)


## A water jet: the hiss of the stream leaving the nozzle and the rush of the spray; a monitor is heavier, with more of
## the low rush. Two seconds that loop.
static func _water_sound(monitor: bool) -> AudioStreamWAV:
	var rate := 22050
	var fade := 2205
	var n := rate * 2 + fade
	var s := PackedFloat32Array()
	s.resize(n)
	var rng := RandomNumberGenerator.new()
	rng.seed = 81 if monitor else 80
	var lp1 := 0.0
	var lp2 := 0.0
	var low := 0.0
	for i in n:
		var t := float(i) / rate
		var w := rng.randf_range(-1.0, 1.0)
		lp1 = 0.55 * lp1 + 0.45 * w
		lp2 = 0.92 * lp2 + 0.08 * w
		low = 0.98 * low + 0.02 * w
		var hiss := lp1 - lp2
		var flutter := 0.88 + 0.12 * sin(TAU * 3.0 * t + sin(TAU * 0.5 * t))
		s[i] = (hiss * (0.8 if monitor else 1.0) + lp2 * (0.9 if monitor else 0.45) + low * (2.2 if monitor else 0.6)) * flutter
	return PlantLife._wav(_seamless(s, fade), rate)


## The water landing: the patter of drops on steel and the ground, over a soft rush. Two seconds that loop.
static func _splash_sound() -> AudioStreamWAV:
	var rate := 22050
	var fade := 2205
	var n := rate * 2 + fade
	var s := PackedFloat32Array()
	s.resize(n)
	var rng := RandomNumberGenerator.new()
	rng.seed = 82
	var lp := 0.0
	var drops: Array = []
	for i in n:
		var t := float(i) / rate
		if rng.randf() < 0.012:
			drops.append([t, rng.randf_range(1400.0, 4200.0), rng.randf_range(0.2, 0.7)])
		var v := 0.0
		var keep: Array = []
		for d in drops:
			var age: float = t - float(d[0])
			if age < 0.03:
				v += float(d[2]) * sin(TAU * float(d[1]) * age) * exp(-age * 160.0)
				keep.append(d)
		drops = keep
		lp = 0.7 * lp + 0.3 * rng.randf_range(-1.0, 1.0)
		s[i] = v + 0.35 * lp
	return PlantLife._wav(_seamless(s, fade), rate)


## A water spray (a deluge or sprinkler head): a soft fine hiss; foam pouring into a tank is lower and gurgles.
## Two seconds that loop.
static func _spray_sound(foam: bool) -> AudioStreamWAV:
	var rate := 22050
	var fade := 2205
	var n := rate * 2 + fade
	var s := PackedFloat32Array()
	s.resize(n)
	var rng := RandomNumberGenerator.new()
	rng.seed = 84 if foam else 83
	var lp1 := 0.0
	var lp2 := 0.0
	for i in n:
		var t := float(i) / rate
		var w := rng.randf_range(-1.0, 1.0)
		lp1 = 0.3 * lp1 + 0.7 * w
		lp2 = 0.96 * lp2 + 0.04 * w
		if foam:
			s[i] = 2.0 * lp2 * (0.7 + 0.3 * sin(TAU * 2.3 * t + 3.0 * sin(TAU * 0.4 * t)))
		else:
			s[i] = (lp1 - lp2) * 0.9 + 0.3 * lp2
	return PlantLife._wav(_seamless(s, fade), rate)
