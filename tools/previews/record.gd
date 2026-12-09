extends SceneTree

# Records all native-pixel (138x60 @ 15 fps) gameplay preview clips for the Skills menu
# directly from the running game on Level 1's real marble lobby.
# Run: godot-mono --path . --windowed --resolution 400x225 --script tools/previews/record.gd

const OUT_DIR := "/tmp/rent_day_previews"
const CROP_W := 138
const CROP_H := 60
const FRAME_STEP := 4 # 60 Hz / 4 = 15 fps

var _clips := [
	"barrier_1", "barrier_2",
	"dash_1", "dash_2",
	"blink_1", "blink_2",
	"decoy_1", "decoy_2", "decoy_3",
	"slow_motion_1", "slow_motion_2",
	"door_kill_1", "lethal_fists_1",
	"last_one_1", "last_one_2", "ping_1", "ping_2", "teleport_1",
]
var _clip_index := -1
var _tick := 0
var _saved := 0
var _main: Node = null
var _player: Node2D = null
var _enemy: Node2D = null
var _cam: Camera2D = null
var _cam_target := Vector2(434.0, 390.0)
var _cam_offset := Vector2.ZERO
var _bullet_scene: PackedScene = null
var _pistol: Resource = null
var _bat: Resource = null

func _initialize() -> void:
	DirAccess.make_dir_recursive_absolute(OUT_DIR)
	# Ensure GodMode is off in memory during recording so Barrier actually absorbs hits (never saved to disk).
	var dev = load("res://debug/dev_settings.tres")
	if dev:
		dev.set("GodMode", false)
	_bullet_scene = load("res://weapons/bullet.tscn")
	_pistol = load("res://weapons/pistol.tres")
	_bat = load("res://weapons/bat.tres")
	var only := OS.get_environment("PREVIEW_ONLY").strip_edges()
	if only != "":
		_clips = only.split(",", false)
	_start_next_clip()

func _release_all() -> void:
	for act in ["move_left", "move_right", "move_up", "move_down", "dash", "barrier", "blink", "decoy", "ping", "teleport", "slow_motion", "shoot"]:
		if Input.is_action_pressed(act):
			Input.action_release(act)

func _clear_pause() -> void:
	if paused:
		paused = false
	if _main and is_instance_valid(_main):
		for child in _main.get_children():
			if child.name != "HUD" and child is CanvasLayer:
				child.queue_free()

func _start_next_clip() -> void:
	_release_all()
	Engine.time_scale = 1.0
	if _main and is_instance_valid(_main):
		_main.free()
		_main = null
	_clip_index += 1
	if _clip_index >= _clips.size():
		print("RECORDED ALL CLIPS OK")
		quit(0)
		return

	var clip: String = _clips[_clip_index]
	var clip_dir: String = OUT_DIR.path_join(clip)
	DirAccess.make_dir_recursive_absolute(clip_dir)
	var dir := DirAccess.open(clip_dir)
	if dir:
		for f in dir.get_files():
			if f.ends_with(".png"):
				dir.remove(f)
	_tick = 0
	_saved = 0
	print("recording ", clip, "...")

	var scene: PackedScene = load("res://main.tscn")
	_main = scene.instantiate()
	root.add_child(_main)
	current_scene = _main

func _setup_stage(clip: String) -> void:
	var hud = _main.get_node_or_null("HUD")
	if hud:
		if clip.begins_with("last_one_") or clip.begins_with("ping_"):
			hud.visible = true
			for child in hud.get_children():
				if child.name != "EnemyTracker":
					child.visible = false
		else:
			hud.visible = false
	_player = get_first_node_in_group("player")
	_cam = _player.get_node_or_null("Camera") if _player else null
	if _cam:
		_cam.position_smoothing_enabled = false
		_cam.top_level = true
		_cam.limit_left = -10000
		_cam.limit_top = -10000
		_cam.limit_right = 10000
		_cam.limit_bottom = 10000

	# Clear existing level enemies so they don't photobomb the stage
	for e in get_nodes_in_group("enemies"):
		if is_instance_valid(e):
			e.queue_free()
	_enemy = null

	# Default open marble lobby center (clean, bright, zero pillars blocking view)
	_cam_target = Vector2(434.0, 390.0)
	_player.set("BarrierTime", 1.75)

	match clip:
		"barrier_1":
			_player.global_position = Vector2(422.0, 390.0)
			_warp_world(Vector2(470.0, 390.0))
		"barrier_2":
			_player.global_position = Vector2(398.0, 390.0)
			_warp_world(Vector2(474.0, 390.0))
			_enemy = _spawn_enemy(Vector2(474.0, 390.0), 180.0)
		"dash_1":
			_cam_target = Vector2(396.0, 390.0)
			_player.global_position = Vector2(380.0, 390.0)
			_warp_world(Vector2(488.0, 390.0))
		"dash_2":
			_cam_target = Vector2(424.0, 390.0)
			_player.global_position = Vector2(382.0, 390.0)
			_warp_world(Vector2(482.0, 390.0))
			_enemy = _spawn_enemy(Vector2(482.0, 390.0), 180.0)
		"blink_1":
			_player.global_position = Vector2(390.0, 390.0)
			_warp_world(Vector2(474.0, 390.0))
		"blink_2":
			# Solid wall between Lounge (x < 248) and Lobby (x > 256) at y = 278 (wide open floor on both sides)
			_cam_target = Vector2(248.0, 278.0)
			_player.global_position = Vector2(284.0, 278.0)
			_warp_world(Vector2(210.0, 278.0))
		"decoy_1":
			# Solid wall at x = 248 so the decoy marches left, hits the wall, and steers upward
			_cam_target = Vector2(280.0, 404.0)
			_player.global_position = Vector2(314.0, 412.0)
			_warp_world(Vector2(236.0, 412.0))
		"decoy_2":
			_player.global_position = Vector2(390.0, 392.0)
			_warp_world(Vector2(476.0, 392.0))
			_enemy = _spawn_enemy(Vector2(476.0, 392.0), 180.0)
		"decoy_3":
			# Melee guard facing right (away from player); player stays safely left while decoy marches past him so he reacts and chases it across the room
			_cam_target = Vector2(446.0, 390.0)
			_player.global_position = Vector2(390.0, 404.0)
			_warp_world(Vector2(516.0, 394.0))
			_enemy = _spawn_enemy(Vector2(436.0, 374.0), 0.0, _bat, 0.06)
			_enemy.set("ChargeSpeed", 122.0)
			_enemy.set("SwingRange", 0.0)
		"slow_motion_1":
			_player.global_position = Vector2(394.0, 384.0)
			_warp_world(Vector2(474.0, 384.0))
			_enemy = _spawn_enemy(Vector2(474.0, 384.0), 180.0)
		"slow_motion_2":
			_player.global_position = Vector2(394.0, 382.0)
			_warp_world(Vector2(474.0, 392.0))
			_enemy = _spawn_enemy(Vector2(474.0, 390.0), 180.0)
		"door_kill_1":
			# Real doorway (Door2 at 420,176..216) between two walled rooms on Level 1
			get_root().get_node("Settings").call("EnablePreviewPassive", "door_kill")
			_cam_target = Vector2(422.0, 196.0)
			_player.global_position = Vector2(382.0, 196.0)
			_warp_world(Vector2(458.0, 196.0))
			_enemy = _spawn_enemy(Vector2(438.0, 196.0), 180.0)
		"lethal_fists_1":
			# Real room brawl: player rushes through 3 guards in rapid bare-handed succession
			get_root().get_node("Settings").call("EnablePreviewPassive", "lethal_fists")
			_cam_target = Vector2(414.0, 390.0)
			_player.global_position = Vector2(386.0, 390.0)
			_warp_world(Vector2(420.0, 386.0))
			_enemy = _spawn_enemy(Vector2(416.0, 388.0), 180.0)
			_spawn_enemy(Vector2(452.0, 376.0), 180.0)
			_spawn_enemy(Vector2(486.0, 390.0), 180.0)
		"last_one_1":
			# Single surviving guard highlighted with hot-pink brackets + bobbing pointer arrow
			get_root().get_node("Settings").call("EnablePreviewPassive", "last_one")
			_cam_target = Vector2(432.0, 390.0)
			_player.global_position = Vector2(394.0, 392.0)
			_warp_world(Vector2(468.0, 392.0))
			_enemy = _spawn_enemy(Vector2(468.0, 392.0), 0.0)
		"last_one_2":
			# Single surviving guard completely off-screen to the right; hot-pink edge arrow guides the player toward him
			get_root().get_node("Settings").call("EnablePreviewPassive", "last_one")
			_cam_target = Vector2(314.0, 390.0)
			_player.global_position = Vector2(416.0, 390.0)
			_warp_world(Vector2(500.0, 390.0))
			_enemy = _spawn_enemy(Vector2(760.0, 390.0), 180.0)
		"ping_1":
			# Player pulses Ping in the room: expanding cyan ring + markers on all 3 living guards
			get_root().get_node("Settings").call("EnablePreviewPassive", "ping")
			_cam_target = Vector2(430.0, 390.0)
			_player.global_position = Vector2(430.0, 392.0)
			_warp_world(Vector2(470.0, 386.0))
			_enemy = _spawn_enemy(Vector2(386.0, 384.0), 180.0)
			_spawn_enemy(Vector2(474.0, 382.0), 0.0)
			_spawn_enemy(Vector2(464.0, 408.0), 90.0)
		"ping_2":
			# Player pulses Ping with 3 guards completely off-screen; cyan edge arrows point toward every unseen enemy
			get_root().get_node("Settings").call("EnablePreviewPassive", "ping")
			_cam_target = Vector2(314.0, 390.0)
			_player.global_position = Vector2(416.0, 390.0)
			_warp_world(Vector2(500.0, 390.0))
			_enemy = _spawn_enemy(Vector2(720.0, 300.0), 180.0)
			_spawn_enemy(Vector2(720.0, 390.0), 180.0)
			_spawn_enemy(Vector2(720.0, 480.0), 180.0)

		"teleport_1":
			# The map pulls out, the cursor picks a spot across the lobby, he sinks into a shadow pool and rises out there
			get_root().get_node("Settings").call("EnablePreviewPassive", "teleport")
			_cam_target = Vector2(432.0, 390.0)
			_player.global_position = Vector2(384.0, 392.0)
			_warp_zoomed(Vector2(400.0, 384.0))

	_cam_offset = _cam_target - _player.global_position if _player else Vector2.ZERO
	if _cam:
		_cam.global_position = _cam_target

func _spawn_enemy(pos: Vector2, facing_deg: float, weapon: Resource = null, reaction: float = 99.0) -> Node2D:
	var scene: PackedScene = load("res://enemies/enemy.tscn")
	var e: Node2D = scene.instantiate()
	e.position = pos
	e.set("FacingDegrees", facing_deg)
	e.set("StartWeapon", weapon if weapon != null else _pistol)
	e.set("LookEvery", 0.05)
	e.set("NoticeTime", 0.05)
	e.set("ReactionTime", reaction)
	e.set("FarReaction", 0.0)
	e.set("BehindReaction", 0.0)
	e.set("RandomReaction", 0.0)
	_main.add_child(e)
	return e

func _fire_enemy_bullet(from: Vector2, dir: Vector2, speed: float = 520.0) -> void:
	var b: Area2D = _bullet_scene.instantiate()
	b.global_position = from
	b.rotation = dir.angle()
	b.set("Speed", speed)
	b.collision_mask = 1 | 2 | 32 | 64 # World | Player | Doors | Glass
	_main.add_child(b)

func _warp_world(world_pos: Vector2) -> void:
	var vp: Vector2 = Vector2(root.size)
	var hud_pos := Vector2(200.0, 112.5) + (world_pos - _cam_target)
	Input.warp_mouse(Vector2(hud_pos.x * vp.x / 400.0, hud_pos.y * vp.y / 225.0))

# Like _warp_world, through the camera's zoom (the teleport's map view).
func _warp_zoomed(world_pos: Vector2) -> void:
	var vp: Vector2 = Vector2(root.size)
	var hud_pos := Vector2(200.0, 112.5) + (world_pos - _cam_target) * (_cam.zoom if _cam else Vector2.ONE)
	Input.warp_mouse(Vector2(hud_pos.x * vp.x / 400.0, hud_pos.y * vp.y / 225.0))

func _capture_frame(clip: String) -> void:
	var full: Image = root.get_texture().get_image()
	if full.get_width() != 400 or full.get_height() != 225:
		full.resize(400, 225, Image.INTERPOLATE_NEAREST)
	var cx: int = 400 - CROP_W if (clip == "last_one_2" or clip == "ping_2") else 200 - int(CROP_W / 2)
	var cy: int = 112 - int(CROP_H / 2)
	var crop: Image = full.get_region(Rect2i(cx, cy, CROP_W, CROP_H))
	crop.save_png(OUT_DIR.path_join(clip).path_join("%03d.png" % _saved))
	_saved += 1

func _process(_delta: float) -> bool:
	_clear_pause()
	if _clip_index < 0 or _clip_index >= _clips.size():
		return false

	var clip: String = _clips[_clip_index]
	_tick += 1

	if _tick == 3:
		_setup_stage(clip)
		return false
	if _tick < 8:
		if _cam:
			_cam.global_position = _cam_target
		return false

	if _player and is_instance_valid(_player):
		_cam_target = _cam_target.lerp(_player.global_position + _cam_offset, 0.22)
	if _cam:
		_cam.global_position = _cam_target

	var t := _tick - 8 # clip frame counter (60 Hz real frames)
	var total_ticks := 120

	match clip:
		"barrier_1":
			total_ticks = 148
			if t == 4:
				Input.action_press("move_right")
			elif t == 14:
				Input.action_release("move_right")
				Input.action_press("barrier")
			elif t == 16:
				Input.action_release("barrier")
		"barrier_2":
			total_ticks = 96
			if t == 10:
				Input.action_press("barrier")
			elif t == 12:
				Input.action_release("barrier")
			elif t == 32 and _enemy and is_instance_valid(_enemy):
				_fire_enemy_bullet(_enemy.global_position + Vector2(-14, 0), Vector2.LEFT, 420.0)
		"dash_1":
			total_ticks = 76
			if t == 10:
				Input.action_press("move_right")
				Input.action_press("dash")
			elif t == 12:
				Input.action_release("dash")
				Input.action_release("move_right")
		"dash_2":
			total_ticks = 84
			if t == 14 and _enemy and is_instance_valid(_enemy):
				_fire_enemy_bullet(_enemy.global_position + Vector2(-14, 0), Vector2.LEFT, 360.0)
			elif t == 18:
				Input.action_press("move_right")
				Input.action_press("dash")
			elif t == 20:
				Input.action_release("dash")
				Input.action_release("move_right")
		"blink_1":
			total_ticks = 88
			_warp_world(Vector2(474.0, 390.0))
			if t == 18:
				Input.action_press("blink")
			elif t == 20:
				Input.action_release("blink")
		"blink_2":
			total_ticks = 92
			_warp_world(Vector2(210.0, 278.0))
			if t == 18:
				Input.action_press("blink")
			elif t == 20:
				Input.action_release("blink")
		"decoy_1":
			total_ticks = 124
			_warp_world(Vector2(236.0, 412.0))
			if t == 12:
				Input.action_press("decoy")
			elif t == 14:
				Input.action_release("decoy")
		"decoy_2":
			total_ticks = 112
			_warp_world(Vector2(476.0, 392.0))
			if t == 8:
				Input.action_press("decoy")
			elif t == 10:
				Input.action_release("decoy")
			elif t == 14:
				Input.action_press("move_down")
			elif t == 20:
				Input.action_release("move_down")
			elif t == 26 and _enemy and is_instance_valid(_enemy):
				var decoy = _main.get_node_or_null("Decoy")
				if decoy:
					var aim_dir: Vector2 = (decoy.global_position - _enemy.global_position).normalized()
					_fire_enemy_bullet(_enemy.global_position + aim_dir * 14.0, aim_dir, 460.0)
		"decoy_3":
			total_ticks = 76
			_warp_world(Vector2(516.0, 394.0))
			if t == 4:
				Input.action_press("decoy")
			elif t == 6:
				Input.action_release("decoy")
		"slow_motion_1":
			total_ticks = 116
			if t == 8 and _enemy and is_instance_valid(_enemy):
				_fire_enemy_bullet(_enemy.global_position + Vector2(-14, 0), Vector2.LEFT, 360.0)
			elif t == 12:
				Input.action_press("slow_motion")
				Input.action_press("move_down")
			elif t == 36:
				Input.action_release("move_down")
			elif t == 40 and _enemy and is_instance_valid(_enemy):
				_fire_enemy_bullet(_enemy.global_position + Vector2(-14, 0), Vector2(-1.0, 0.14).normalized(), 360.0)
			elif t == 88:
				Input.action_release("slow_motion")
		"slow_motion_2":
			total_ticks = 116
			if t == 8:
				Input.action_press("slow_motion")
				Input.action_press("move_right")
				Input.action_press("move_down")
			elif t == 14 and _enemy and is_instance_valid(_enemy):
				_fire_enemy_bullet(_enemy.global_position + Vector2(-14, -4), Vector2(-1.0, -0.06).normalized(), 340.0)
			elif t == 34:
				Input.action_release("move_down")
			elif t == 50:
				Input.action_press("move_up")
			elif t == 78:
				Input.action_release("move_right")
				Input.action_release("move_up")
			elif t == 88:
				Input.action_release("slow_motion")
		"door_kill_1":
			total_ticks = 80
			_warp_world(Vector2(458.0, 196.0))
			if t == 6:
				Input.action_press("move_right")
			elif t == 34:
				Input.action_release("move_right")
		"lethal_fists_1":
			total_ticks = 88
			if t < 24:
				_warp_world(Vector2(422.0, 388.0))
			elif t < 44:
				_warp_world(Vector2(456.0, 376.0))
			else:
				_warp_world(Vector2(492.0, 390.0))
			# Rush guard 1 -> punch
			if t == 4:
				Input.action_press("move_right")
			elif t == 14:
				Input.action_press("shoot")
			elif t == 18:
				Input.action_release("shoot")
			# Pivot up-right into guard 2 -> punch
			elif t == 24:
				Input.action_press("move_up")
			elif t == 32:
				Input.action_release("move_up")
				Input.action_press("shoot")
			elif t == 36:
				Input.action_release("shoot")
			# Pivot down-right into guard 3 -> punch
			elif t == 44:
				Input.action_press("move_down")
			elif t == 52:
				Input.action_release("move_down")
				Input.action_press("shoot")
			elif t == 58:
				Input.action_release("shoot")
				Input.action_release("move_right")
		"last_one_1":
			total_ticks = 76
			_warp_world(Vector2(468.0, 392.0))
			if t == 16:
				Input.action_press("move_right")
			elif t == 38:
				Input.action_release("move_right")
		"last_one_2":
			total_ticks = 76
			_warp_world(Vector2(500.0, 390.0))
			if t == 14:
				Input.action_press("move_right")
			elif t == 36:
				Input.action_release("move_right")
		"ping_1":
			total_ticks = 92
			_warp_world(Vector2(470.0, 386.0))
			if t == 8:
				Input.action_press("ping")
			elif t == 10:
				Input.action_release("ping")
		"ping_2":
			total_ticks = 92
			_warp_world(Vector2(500.0, 390.0))
			if t == 8:
				Input.action_press("ping")
			elif t == 10:
				Input.action_release("ping")
		"teleport_1":
			total_ticks = 170
			if t < 52:
				_warp_zoomed(Vector2(400.0, 384.0).lerp(Vector2(484.0, 384.0), clamp((t - 16) / 28.0, 0.0, 1.0)))
			if t == 8:
				Input.action_press("teleport")
			elif t == 10:
				Input.action_release("teleport")
			elif t == 50:
				Input.action_press("shoot")
			elif t == 52:
				Input.action_release("shoot")

	if t % FRAME_STEP == 0:
		_capture_frame(clip)

	if t >= total_ticks:
		_start_next_clip()
	return false
