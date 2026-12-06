extends "res://scripts/lobby/part.gd"
## The BOTS box in the yard (owner 2026-12-05: play every game with or without bots): a little control box on
## a post beside the spawn, left of the path, facing the spawn. Its LED says BOTS ON / BOTS OFF; the host
## aims at ON or OFF and LEFT CLICKS (world buttons, scripts/world_buttons.gd). Anyone else gets HOST ONLY on
## the LED. The choice is a server-session setting (scripts/bots.gd, a static: it outlives the lobby).
## Clients learn it from a small broadcast (the vote menu's player ranges count bots when it's ON).

const Bots = preload("res://scripts/bots.gd")
const WorldButtons = preload("res://scripts/world_buttons.gd")
const SPOT := Vector3(-2.5, 0, 0.8)   # the post's foot (the signpost is at +2.6, 1.2)
const YAW := 20.0                     # turned a little toward the spawn (0, z 4)
const ON_COL := Color(0.35, 0.9, 0.4)
const OFF_COL := Color(1.0, 0.4, 0.3)

var id := "bots"     # world-button handler id
var _sync_t := 0.0


func build() -> void:
	var root := Node3D.new()
	root.name = "BotsBox"
	root.position = SPOT
	root.rotation_degrees.y = YAW
	add_child(root)
	Build.box(root, Vector3(0.12, 1.0, 0.12), Vector3(0, 0.5, 0), Build.SIGN_WOOD)
	# the box: a slanted metal face toward +z (the spawn)
	Build.box(root, Vector3(0.95, 0.7, 0.22), Vector3(0, 1.25, 0), Color(0.22, 0.24, 0.28))
	Build.box(root, Vector3(0.99, 0.06, 0.26), Vector3(0, 1.62, 0), Color(0.95, 0.75, 0.2))   # a yellow lid
	var face := Vector3(0, 1.25, 0.111)
	var label := Build.label(root, "BOTS", face + Vector3(0, 0.25, 0.005), 11, Color(1, 0.95, 0.8), false)
	label.double_sided = false
	var B = mode.buttons
	B.led(self, "state", root, WorldButtons.face(face + Vector3(0, 0.08, 0), Vector3(0, 0, 1), Vector3.UP),
		{"size": Vector2(0.7, 0.16), "text": "BOTS ON", "color": ON_COL, "text_h": 0.11})
	B.add(self, "on", root, WorldButtons.face(face + Vector3(-0.2, -0.17, 0), Vector3(0, 0, 1), Vector3.UP),
		{"label": "BOTS ON (every game fills empty places)", "glyph": "ON", "color": ON_COL, "size": Vector3(0.28, 0.07, 0.2), "glyph_h": 0.09, "led": "state"})
	B.add(self, "off", root, WorldButtons.face(face + Vector3(0.2, -0.17, 0), Vector3(0, 0, 1), Vector3.UP),
		{"label": "BOTS OFF (people only)", "glyph": "OFF", "color": OFF_COL, "size": Vector3(0.28, 0.07, 0.2), "glyph_h": 0.09, "led": "state"})


func server_start() -> void:
	_show()


func tick(dt: float) -> void:
	_sync_t -= dt
	if _sync_t <= 0.0:
		_sync_t = 2.0   # (late joiners: the vote menu reads it)
		_show()


func _show() -> void:
	var on := Bots.on()
	mode.buttons.set_led(id, "state", "BOTS ON" if on else "BOTS OFF", ON_COL if on else OFF_COL)
	bcast("_c_bots", [on])


@rpc("authority", "call_remote", "reliable")
func _c_bots(on: bool) -> void:
	Bots.setting = "on" if on else "off"


# ------------------------------------------------------------------ world-button handler (server)

func button_enabled(pid: int, _bid: String) -> bool:
	return Net.is_host(pid) or (pid == 1 and not Net.dedicated)


func button_refused(pid: int, _bid: String, why: String) -> void:
	if why == "disabled":
		mode.buttons.flash(pid, id, "state", "HOST ONLY")


func on_button(pid: int, bid: String) -> void:
	var was := Bots.on()
	Bots.set_on(bid == "on")
	_show()
	if was != Bots.on():   # (no on-screen line: the LED says it)
		Net.log_line("Bots %s (%s)" % ["on" if Bots.on() else "off", mode.pname_of(pid)])


# ------------------------------------------------------------------ client

## The ON / OFF caps light up for the host only (the others see them dark: HOST ONLY).
func button_lit(bid: String) -> bool:
	if not Net.i_am_host():
		return false
	return (bid == "on") != Bots.on()   # (the one that would change something)


func button_chip(_bid: String, _lit: bool) -> String:
	return "" if Net.i_am_host() else "host only"
