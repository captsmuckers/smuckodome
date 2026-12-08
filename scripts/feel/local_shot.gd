extends Node
## Client: the effects of MY OWN shots, played on the frame of the press (game_feel_guide.md tier 1), kept on
## a short leash so a shot the server refuses can be cut short: its sound stops and its tracer / flash nodes
## go. The server never sends the shooter its own echo (the modes skip that peer), so nothing plays twice.
## Sounds come from the same audio/<event>/ folders as Audio.at and count in Audio.tally (labs).
##
## Every effect belongs to a shot (begin() returns its number); refuse(n_server, in_flight_s) compares the
## server's count of shots it fired for me with mine, leaving out the shots still on their way to it, and cuts
## the newest ones the server never fired.

const Audio = preload("res://scripts/audio.gd")

var stats := {"shots": 0, "cut": 0, "cut_shots": 0, "sounds": 0, "nodes": 0}
var log: Array = []              # (labs) [usec, what] newest last, capped
var n := 0                       # shots I've played (comparable with the server's count)
var _shots: Array = []           # [shot number, start usec] recent shots
var _players: Array = []         # [AudioStreamPlayer, shot number]
var _fx: Array = []              # [Node or null, shot number, end usec] (null: headless, timed only)
var _bank := {}
var _np := 0
var _cur := 0                    # the shot effects are being added to now (0 = not a shot: a dry click, a reload)
static var _headless: bool = DisplayServer.get_name() == "headless"
const POOL := 6


func _ready() -> void:
	if _headless:
		return
	for k in POOL:
		var p := AudioStreamPlayer.new()
		p.bus = "SFX"
		add_child(p)
		_players.append([p, 0])


func _mark(what: String) -> void:
	log.append([Time.get_ticks_usec(), what])
	if log.size() > 64:
		log.pop_front()


## A new shot of mine: the effects that follow belong to it.
func begin() -> int:
	n += 1
	_cur = n
	stats.shots = int(stats.shots) + 1
	_shots.append([n, Time.get_ticks_usec()])
	if _shots.size() > 32:
		_shots.pop_front()
	_mark("shot")
	return n


## Effects that aren't a shot (a dry click, a reload) from here on.
func end() -> void:
	_cur = 0


## A sound of mine, flat (the gun is at my shoulder), stoppable while it belongs to a shot.
func sound(event: String, vol := 1.0, pitch := 1.0) -> void:
	if Audio.tallying:
		Audio.tally[event] = int(Audio.tally.get(event, 0)) + 1
	stats.sounds = int(stats.sounds) + 1
	_mark("sound:" + event)
	_fx.append([null, _cur, Time.get_ticks_usec() + 450000])
	_trim()
	if _headless or _players.is_empty():
		return
	if not _bank.has(event):
		_bank[event] = Audio.load_event(event)
	var s: Array = _bank[event]
	if s.is_empty():
		return
	var slot: Array = _players[_np]
	_np = (_np + 1) % _players.size()
	var p: AudioStreamPlayer = slot[0]
	p.stream = s[randi() % s.size()]
	p.volume_db = linear_to_db(clampf(vol, 0.05, 2.0)) - 3.0
	p.pitch_scale = pitch * randf_range(0.98, 1.02)
	p.play()
	slot[1] = _cur


## A tracer / flash node of the current shot (it frees itself; a cut frees it early). life: how long it shows.
func track(nd: Node, what := "fx", life := 0.25) -> void:
	stats.nodes = int(stats.nodes) + 1
	_mark(what)
	_fx.append([nd, _cur, Time.get_ticks_usec() + int(life * 1e6)])
	_trim()


func _trim() -> void:
	if _fx.size() > 48:
		_fx.pop_front()


## The server refused a pull and has fired `server_n` shots for me in all. Shots of mine from the last
## `in_flight` seconds hadn't reached it when it said so; of the older ones, any past its count never
## happened: cut them. Returns how many shots were cut.
func refuse(server_n: int, in_flight: float) -> int:
	return refuse_at(server_n, Time.get_ticks_usec() - int(in_flight * 1e6))


## The same with the cut-off given as a clock (usec): shots after it are still on their way.
func refuse_at(server_n: int, lim: int) -> int:
	var cut_ids := {}
	var keep: Array = []
	var newer: Array = []
	for sh in _shots:
		if int(sh[1]) > lim:
			newer.append(sh)
		elif int(sh[0]) > server_n:
			cut_ids[int(sh[0])] = true   # (seen by the server, past its count: it never fired)
		else:
			keep.append(sh)
	if not cut_ids.is_empty():
		_cut(cut_ids)
		stats.cut_shots = int(stats.cut_shots) + cut_ids.size()
	# in step again: the shots still on their way are numbered on from the server's count
	var remap := {}
	for i in newer.size():
		var nid := server_n + i + 1
		remap[int(newer[i][0])] = nid
		newer[i][0] = nid
		keep.append(newer[i])
	if not remap.is_empty():
		for slot in _players:
			slot[1] = int(remap.get(int(slot[1]), slot[1]))
		for e in _fx:
			e[1] = int(remap.get(int(e[1]), e[1]))
	_shots = keep
	n = server_n + newer.size()
	stats.cut = int(stats.cut) + 1
	_mark("refuse:%d" % cut_ids.size())
	return cut_ids.size()


func _cut(ids: Dictionary) -> void:
	for slot in _players:
		if ids.has(int(slot[1])) and (slot[0] as AudioStreamPlayer).playing:
			(slot[0] as AudioStreamPlayer).stop()
	var keep: Array = []
	for e in _fx:
		if ids.has(int(e[1])):
			if e[0] != null and is_instance_valid(e[0]):
				(e[0] as Node).queue_free()
		else:
			keep.append(e)
	_fx = keep


## Effects of mine still playing (labs: after a refusal its shot's must be gone). shot: 0 = all.
func alive(shot := 0) -> int:
	var now := Time.get_ticks_usec()
	var c := 0
	for e in _fx:
		if (shot == 0 or int(e[1]) == shot) and int(e[2]) > now and (e[0] == null or is_instance_valid(e[0])):
			c += 1
	return c
