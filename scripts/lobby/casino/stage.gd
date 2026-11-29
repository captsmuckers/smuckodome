extends "res://scripts/lobby/casino/table.gd"
## The KARAOKE stage (casino.md 4, bar comedy): step on the stage and your voice reaches the whole room
## (a range boost) with its own echo, under a spotlight. No lyrics on screen; sing whatever. A tomato
## bucket (pies, the mode's stock_pies) refills by the stage while someone is singing, for the audience.
## Drunk karaoke with the slur effects is the headline act. Also the Regulars: three ambient patrons
## (visual only: one never leaves slot machine #4, one cheers at craps, one is asleep at the bar).

const BOOST := 30.0
const PIES := 3

var singers := {}
var _pie_t := 0.0
var st := {"songs": 0}

# client
var _spot: SpotLight3D = null
var cs := {}


func _init() -> void:
	id = "stage"


func on_stage(pos: Vector3) -> bool:
	var d := pos - L.at(L.STAGE)
	return absf(d.x) < L.STAGE_SIZE.x * 0.5 and absf(d.z) < L.STAGE_SIZE.z * 0.5 and d.y > 0.2 and d.y < 2.5


func build() -> void:
	load("res://scripts/voice.gd").echo_zone(self, L.at(L.STAGE + Vector3(0, 1.5, 0)), Vector3(L.STAGE_SIZE.x, 3.0, L.STAGE_SIZE.z), 0.7)
	Build.box(self, Vector3(2.0, 0.2, 0.5), L.at(L.STAGE + Vector3(0, 0.1, L.STAGE_SIZE.z * 0.5 + 0.25)), L.PANEL)   # a step up
	Build.cyl(self, 0.3, 0.5, L.at(L.STAGE + Vector3(L.STAGE_SIZE.x * 0.5 + 0.6, 0.25, L.STAGE_SIZE.z * 0.5 + 0.4)), Color(0.75, 0.75, 0.8))
	Build.hint(self, "TOMATOES (for the audience)", L.at(L.STAGE + Vector3(L.STAGE_SIZE.x * 0.5 + 0.6, 1.2, L.STAGE_SIZE.z * 0.5 + 0.4)), 18, Color(1, 0.6, 0.5), 6.0)
	if DisplayServer.get_name() != "headless" and not Net.dedicated:
		_spot = SpotLight3D.new()
		_spot.light_color = Color(1, 0.9, 0.8)
		_spot.light_energy = 0.0
		_spot.spot_range = 8.0
		_spot.spot_angle = 22.0
		add_child(_spot)
		_spot.look_at_from_position(L.at(L.STAGE + Vector3(0, 4.5, 3.0)), L.at(L.STAGE + Vector3(0, 0.4, 0)), Vector3.UP)
	# The Regulars (ambient; they never bet real chips)
	L.npc(self, "character-male-f", L.stool_pos(L.SLOT_N - 1) + Vector3(0.1, 0, 0.95), -125.0)   # (beside the last machine, watching it: players use the console)
	L.npc(self, "character-female-c", L.at(Vector3(8.6, 0, 3.6)), -140.0, "idle")
	var sleeper := L.npc(self, "character-male-b", L.at(Vector3(L.PATRON_X + 0.2, 0, 10.9)), 90.0)
	if sleeper != null:
		sleeper.rotation_degrees.x = 18.0   # slumped over the bar
	Build.hint(self, "Z z z", L.at(Vector3(L.PATRON_X + 0.2, 1.9, 10.9)), 26, Color(0.7, 0.8, 1.0), 8.0)
	key_hint("KARAOKE: get on stage and sing (the whole room hears you)", L.at(L.STAGE + Vector3(0, 2.4, 1.6)), 6.0)


func tick(dt: float) -> void:
	var now := {}
	for p in inside_players():
		if on_stage(p.global_position):
			now[p.peer_id] = true
	for pid in now:
		if not singers.has(pid):
			mode.voice_range_boost(pid, BOOST)
			st.songs += 1
			note(pid, "You're on stage: the whole room can hear you. SING!", false)
	for pid in singers:
		if not now.has(pid):
			mode.voice_range_boost(pid, 0.0)
	if now.size() != singers.size():
		bcast("_c_state", [{"on": not now.is_empty()}])
	singers = now
	if not singers.is_empty():
		_pie_t -= dt
		if _pie_t <= 0.0:
			_pie_t = 3.0
			mode.stock_pies(L.at(L.STAGE + Vector3(L.STAGE_SIZE.x * 0.5 + 0.6, 0.6, L.STAGE_SIZE.z * 0.5 + 0.4)), PIES, 0.15)
			for id in mode._pie_pile:
				var e = casino.alive(id)
				if e != null:
					e.set_meta("zone", "casino")


func teardown() -> void:
	for pid in singers:
		mode.voice_range_boost(pid, 0.0)


func on_join(pid: int) -> void:
	to_peer(pid, "_c_state", [{"on": not singers.is_empty()}])


@rpc("authority", "call_remote", "reliable")
func _c_state(s: Dictionary) -> void:
	cs = s
	if _spot != null:
		_spot.light_energy = 6.0 if bool(s.get("on", false)) else 0.0


func panel(p) -> Dictionary:
	if not on_stage(p.global_position):
		return {}
	return {"title": "KARAOKE", "how": "On stage your voice reaches the whole room. The audience has tomatoes.", "bet": "", "keys": "Talk to sing    walk off to stop", "hot": true}


func prompt(p) -> String:
	if on_stage(p.global_position):
		return "You're on stage: SING (the whole room hears you)"
	return ""
