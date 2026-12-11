## The monitors of the control rooms (control_room.gd draws them, room.gd keeps the room): each
## shows what DWSIM draws for it (ScreenHost on DWSIM's side), the flowsheet of the area of its desk,
## the whole flowsheet or the trends of the area. The window subscribes the monitors the camera sees,
## at the size in pixels each one takes on the screen, and DWSIM sends the tiles that changed; the
## PNGs are read on a worker thread and at most one frame goes onto the monitors each frame of the
## window. Sitting at a desk, a click on a monitor brings it up close (focus): the mouse and the keys
## then work the screen as in DWSIM, until Esc.
extends Node

## The widths the window asks for (16:9), so that moving a little does not ask for a new size.
const SIZES := [192, 256, 384, 512, 768, 1024, 1280, 1600, 1920, 2560, 3840]
## Monitors further than this are not subscribed, m.
const FAR := 16.0
## At most this many monitors are subscribed at once.
const MAX_SCREENS := 40
## How often the subscription is looked at, s.
const EVERY := 0.4

var main: Node
var keeper: Node

## id -> {mesh, src, w, h, img, tex, mat, seq, building, seat, size}
var monitors := {}
var _built_for := ""
var _clock := 0.0
var _last_sub := ""
## The monitors were drawn again: the next subscription asks for whole frames.
var _fresh := false
var _queue: Array = []
var _task := -1
var _task_result: Dictionary = {}
var _task_msg: Dictionary = {}

## The monitor seen up close, or "".
var focused := ""
var _focus_t := 0.0
var _down := false

## Frames put on monitors (for the checks).
var frames_applied := 0
var subscribed: Array = []


func _init(owner_main: Node, owner_keeper: Node) -> void:
	main = owner_main
	keeper = owner_keeper


# --- the monitors of the buildings -----------------------------------------------------------------

## What each monitor of a desk shows, by how many monitors the desk has: the area of the desk on the
## first, the trends of the area, the whole flowsheet, and a second view of the area.
static func sources_for(desk: int, count: int) -> Array:
	var area := "area:%d" % desk
	var trend := "trend:%d" % desk
	match count:
		2:
			return [area, trend]
		3:
			return [trend, area, "flowsheet"]
	# 2 x 2: the lower row (indices 0, 1) is the one the operator works on
	return [area, area, "flowsheet", trend]


func _rebuild() -> void:
	for id in monitors.keys():
		var m: Dictionary = monitors[id]
		if is_instance_valid(m["mesh"]):
			(m["mesh"] as MeshInstance3D).material_override = ControlRoomModel.screen_material("desk")
	monitors.clear()
	var list: Array = keeper.buildings()
	for bi in list.size():
		var b: Node3D = list[bi]
		var inf: Dictionary = keeper.info(b)
		for seat in inf.get("seats", []):
			var screens: Array = seat["screens"]
			var srcs := sources_for(int(seat["index"]), screens.size())
			for k in screens.size():
				var id := "b%d.d%d.m%d" % [bi, int(seat["index"]), k]
				# the picture as it is, without the light of the room on it (a monitor gives its own)
				var mat := StandardMaterial3D.new()
				mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
				mat.albedo_color = Color(0.07, 0.11, 0.16)
				(screens[k] as MeshInstance3D).material_override = mat
				monitors[id] = {"mesh": screens[k], "src": srcs[k], "w": 0, "h": 0, "img": null, "tex": null, "mat": mat,
					"seq": 0, "building": b, "seat": seat, "size": (screens[k].mesh as QuadMesh).size}
	_built_for = _signature()
	_last_sub = ""
	_fresh = true


func _signature() -> String:
	var parts := []
	for b in keeper.buildings():
		parts.append(str(b.get_instance_id()) + ":" + str((keeper.info(b).get("seats", []) as Array).size()))
	return ",".join(parts)


# --- each frame -------------------------------------------------------------------------------------

func _process(delta: float) -> void:
	_clock -= delta
	if _clock <= 0.0:
		_clock = EVERY
		if _signature() != _built_for:
			_rebuild()
		_subscribe()
	_drain()
	if focused != "":
		_focus_t = minf(1.0, _focus_t + delta * 3.0)


## The monitors the camera sees, at their size on the screen; DWSIM hears of it when it changed.
func _subscribe() -> void:
	var fm = main.field_mode
	var cam: Camera3D = get_viewport().get_camera_3d()
	var want := []
	var walking: bool = fm != null and fm.active and cam != null
	if walking:
		var vp: Vector2 = get_viewport().get_visible_rect().size
		var scale: float = get_window().content_scale_factor if get_window() != null else 1.0
		var tan_half := tan(deg_to_rad(cam.fov) / 2.0) * (vp.x / vp.y if cam.keep_aspect == Camera3D.KEEP_HEIGHT else 1.0)
		var seen := []
		for id in monitors.keys():
			var m: Dictionary = monitors[id]
			var mesh: MeshInstance3D = m["mesh"]
			if not is_instance_valid(mesh) or not mesh.is_visible_in_tree():
				continue
			var c := mesh.global_position
			var d := cam.global_position.distance_to(c)
			if d > FAR or not cam.is_position_in_frustum(c):
				continue
			var n := mesh.global_transform.basis.z.normalized()
			if n.dot(cam.global_position - c) <= 0.0:
				continue
			var size: Vector2 = m["size"]
			var px := size.x / (2.0 * d * tan_half) * vp.x
			if id == focused:
				px = vp.x
			seen.append([d, id, px])
		seen.sort_custom(func(a, b): return a[0] < b[0])
		for e in seen.slice(0, MAX_SCREENS):
			var w := _bucket(float(e[2]))
			want.append({"id": e[1], "src": monitors[e[1]]["src"], "w": w, "h": int(round(w * 9.0 / 16.0)),
				"fps": 10 if e[1] == focused else 1})
	var key := JSON.stringify(want)
	if key == _last_sub and not _fresh:
		return
	_last_sub = key
	if _fresh:
		for w in want:
			w["fresh"] = true
		_fresh = false
	subscribed = want
	if main.link != null:
		main.link.send({"type": "screen.subscribe", "screens": want})


static func _bucket(px: float) -> int:
	for s in SIZES:
		if s >= px * 0.9:
			return s
	return SIZES[-1]


## A frame from DWSIM: it waits its turn for the worker thread.
func receive(m: Dictionary) -> void:
	if not monitors.has(str(m.get("id", ""))):
		return
	# a newer whole frame of the same monitor makes the older ones waiting useless
	if m.has("full"):
		_queue = _queue.filter(func(q): return str(q.get("id", "")) != str(m["id"]))
	_queue.append(m)


func _drain() -> void:
	if _task >= 0:
		if not WorkerThreadPool.is_task_completed(_task):
			return
		WorkerThreadPool.wait_for_task_completion(_task)
		_task = -1
		_apply(_task_msg, _task_result)
	if _queue.is_empty():
		return
	_task_msg = _queue.pop_front()
	_task_result = {}
	var msg := _task_msg
	var out := _task_result
	_task = WorkerThreadPool.add_task(func(): _decode(msg, out))


## Reads the PNGs of a frame (on a worker thread).
static func _decode(m: Dictionary, out: Dictionary) -> void:
	if m.has("full"):
		var img := Image.new()
		if img.load_png_from_buffer(Marshalls.base64_to_raw(str(m["full"]))) == OK:
			img.convert(Image.FORMAT_RGBA8)
			out["full"] = img
		return
	var tiles := []
	for t in m.get("tiles", []):
		var img := Image.new()
		if img.load_png_from_buffer(Marshalls.base64_to_raw(str(t["png"]))) == OK:
			img.convert(Image.FORMAT_RGBA8)
			tiles.append([img, Vector2i(int(t["x"]), int(t["y"]))])
	out["tiles"] = tiles


## Puts a decoded frame on its monitor (on the main thread).
func _apply(m: Dictionary, r: Dictionary) -> void:
	var id := str(m.get("id", ""))
	if not monitors.has(id):
		return
	var mon: Dictionary = monitors[id]
	var w := int(m.get("w", 0))
	var h := int(m.get("h", 0))
	if r.has("full"):
		var img: Image = r["full"]
		mon["img"] = img
		mon["w"] = img.get_width()
		mon["h"] = img.get_height()
		if mon["tex"] == null or (mon["tex"] as ImageTexture).get_size() != Vector2(img.get_size()):
			mon["tex"] = ImageTexture.create_from_image(img)
			var mat: StandardMaterial3D = mon["mat"]
			mat.albedo_texture = mon["tex"]
			mat.albedo_color = Color(1, 1, 1)
		else:
			(mon["tex"] as ImageTexture).update(img)
	elif r.has("tiles"):
		var img: Image = mon["img"]
		if img == null or img.get_width() != w or img.get_height() != h:
			# tiles of a size the monitor does not have yet: they wait for the next whole frame
			return
		for t in r["tiles"]:
			var tile: Image = t[0]
			img.blit_rect(tile, Rect2i(Vector2i.ZERO, tile.get_size()), t[1])
		(mon["tex"] as ImageTexture).update(img)
	mon["seq"] = int(m.get("seq", 0))
	frames_applied += 1


# --- up close ----------------------------------------------------------------------------------------

## The monitor under a point of the window, and where on it: [id, Vector2 pixel] or [].
func monitor_at(screen_pos: Vector2) -> Array:
	var cam: Camera3D = get_viewport().get_camera_3d()
	if cam == null:
		return []
	var from := cam.project_ray_origin(screen_pos)
	var dir := cam.project_ray_normal(screen_pos)
	var best := INF
	var hit := []
	for id in monitors.keys():
		var m: Dictionary = monitors[id]
		var mesh: MeshInstance3D = m["mesh"]
		if not is_instance_valid(mesh) or not mesh.is_visible_in_tree():
			continue
		var uv = _uv(mesh, m["size"], from, dir)
		if uv == null:
			continue
		var d := from.distance_to(mesh.global_position)
		if d < best:
			best = d
			hit = [id, uv]
	return hit


## Where a ray meets the face of a monitor, from 0 to 1 across and down; null when it misses.
static func _uv(mesh: MeshInstance3D, size: Vector2, from: Vector3, dir: Vector3):
	var t := mesh.global_transform
	var n := t.basis.z.normalized()
	var denom := n.dot(dir)
	if absf(denom) < 1e-6:
		return null
	var s := n.dot(t.origin - from) / denom
	if s <= 0.0:
		return null
	var local := t.affine_inverse() * (from + dir * s)
	var u := local.x / size.x + 0.5
	var v := 0.5 - local.y / size.y
	if u < 0.0 or u > 1.0 or v < 0.0 or v > 1.0:
		return null
	return Vector2(u, v)


func focus(id: String) -> void:
	focused = id
	_focus_t = 0.0
	_last_sub = ""
	_clock = 0.0


func unfocus() -> void:
	focused = ""
	_down = false
	_last_sub = ""
	_clock = 0.0


## The camera up close to the focused monitor: it fills the view across, a little back from the glass.
func place_camera(cam: Camera3D, from: Transform3D) -> bool:
	if focused == "" or not monitors.has(focused):
		return false
	var m: Dictionary = monitors[focused]
	var mesh: MeshInstance3D = m["mesh"]
	if not is_instance_valid(mesh):
		focused = ""
		return false
	var size: Vector2 = m["size"]
	var vp: Vector2 = get_viewport().get_visible_rect().size
	var aspect := vp.x / maxf(1.0, vp.y)
	var vfov := deg_to_rad(cam.fov)
	# far enough back for the width (or the height on a narrow window) to fit
	var d := maxf(size.x / 2.0 / (tan(vfov / 2.0) * aspect), size.y / 2.0 / tan(vfov / 2.0)) * 1.04
	var n := mesh.global_transform.basis.z.normalized()
	var to := Transform3D(Basis.looking_at(-n, Vector3.UP), mesh.global_position + n * d)
	cam.global_transform = from.interpolate_with(to, ease(_focus_t, -2.0))
	return true


## The mouse and the keys on the focused monitor; true when the event was used.
func handle(event: InputEvent) -> bool:
	if focused == "":
		return false
	if event is InputEventKey:
		var k := event as InputEventKey
		if not k.pressed:
			return k.keycode != KEY_ESCAPE
		var name := ""
		match k.keycode:
			KEY_HOME, KEY_F: name = "home"
			KEY_EQUAL, KEY_KP_ADD, KEY_PLUS: name = "plus"
			KEY_MINUS, KEY_KP_SUBTRACT: name = "minus"
			KEY_LEFT: name = "left"
			KEY_RIGHT: name = "right"
			KEY_UP: name = "up"
			KEY_DOWN: name = "down"
			KEY_ESCAPE:
				unfocus()
				return true
		if name != "":
			_send_input({"kind": "key", "key": name})
		return true
	if event is InputEventMouseButton or event is InputEventMouseMotion:
		var hit := monitor_at((event as InputEventMouse).position)
		if hit.is_empty() or str(hit[0]) != focused:
			if event is InputEventMouseButton and (event as InputEventMouseButton).pressed and not hit.is_empty():
				# a click on another monitor brings that one up
				focus(str(hit[0]))
			return true
		var m: Dictionary = monitors[focused]
		var px := Vector2(float(hit[1].x) * maxf(1.0, float(m["w"])), float(hit[1].y) * maxf(1.0, float(m["h"])))
		if event is InputEventMouseMotion:
			if _down:
				_send_input({"kind": "move", "x": px.x, "y": px.y, "button": 1})
			return true
		var mb := event as InputEventMouseButton
		match mb.button_index:
			MOUSE_BUTTON_WHEEL_UP, MOUSE_BUTTON_WHEEL_DOWN:
				if mb.pressed:
					_send_input({"kind": "wheel", "x": px.x, "y": px.y, "delta": 1 if mb.button_index == MOUSE_BUTTON_WHEEL_UP else -1})
			MOUSE_BUTTON_LEFT:
				if mb.double_click:
					_send_input({"kind": "dblclick", "x": px.x, "y": px.y, "button": 1})
				elif mb.pressed:
					_down = true
					_send_input({"kind": "down", "x": px.x, "y": px.y, "button": 1})
				else:
					_down = false
					_send_input({"kind": "up", "x": px.x, "y": px.y, "button": 1})
		return true
	return false


## What the focused monitor was last sent (for the checks).
var last_input: Dictionary = {}


func _send_input(d: Dictionary) -> void:
	d["type"] = "screen.input"
	d["id"] = focused
	last_input = d
	if main.link != null:
		main.link.send(d)
