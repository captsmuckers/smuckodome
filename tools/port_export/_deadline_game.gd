extends RefCounted
## Shared by the Deadline rule exporters (deadline_rules.gd, deadline_wire.gd; later deadline_sim.gd, deadline_play.gd).
## Not an area (the leading "_"). games/deadline/game.gd extends round_mode.gd, names the Net autoload and preloads
## engine scripts, so it does not compile under --script. This builds ONE flat script out of the REAL source text with
## tools/port_export/_cut.gd: game.gd's enum and the consts / vars / funcs an exporter names, crowd.gd's enums and
## tuning consts as an inner class `Crowd`, and shims for the engine side:
##   Net      lab, dedicated, short_rounds, players {pid: {}}, is_peer(pid) (pid in peers), is_bot(pid) (pid in bots)
##   game     players_by_peer {pid: FakeP}, is_server, entities {eid: true}, announce / fx / spawn / despawn (logged)
##   crowd    z {id: dict}, alive(), damage() (returns the next scripted result, logged), kill / blast (logged)
##   multiplayer.get_peers() = Net.peers; rpc_id (logged); _fx_all (logged; the real one also calls locally)
##   BotBrain.skill(pid) = 0.5; WF = the real scripts/feel/weapon_feel.gd
## Every logged call goes to `log` in order ([name, args...]); exporters write it into "out".

const Cut = preload("res://tools/port_export/_cut.gd")
const PATH := "res://games/deadline/game.gd"
const CROWD := "res://games/deadline/crowd.gd"

const CROWD_CONSTS := ["KIND_NAMES", "KINDS", "SWIPE_R", "WALK", "JOG", "SPRINT", "SEND_HZ", "FLOW_HZ", "TEAR_T", "CRAWL_HP",
	"CRAWL_CHANCE", "CRAWL_SPD"]

const SHIMS := """
const Floor = preload("res://games/deadline/floor.gd")
const WF = preload("res://scripts/feel/weapon_feel.gd")
const Grid = preload("res://games/deadline/grid.gd")


class BotBrain:
	static func skill(_pid: int) -> float:
		return 0.5


class FakeNet:
	var lab := "deadline_export"
	var dedicated := true
	var short_rounds := false
	var players := {}
	var peers: Array = []
	var bots: Array = []
	var spectating := false
	func is_peer(pid: int) -> bool:
		return peers.has(pid)
	func is_bot(pid: int) -> bool:
		return bots.has(pid)


class FakeP:
	var peer_id := 0
	var eid := 0
	var pname := ""
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var mass := 1.0
	var has_cam := false
	var cam_o := Vector3.ZERO
	var aim := Vector3.FORWARD
	var button_mask := 0
	var knocked := 0.0
	var grab_target = null
	var vehicle = null
	var mods := {}
	var eliminated := false
	var slap_anim := 0.0
	var slap_cd := 0.0
	var face_aim := false
	var aim_flat := Vector3.FORWARD
	var calls: Array = []
	func apply_central_impulse(v: Vector3) -> void:
		calls.append(["imp", peer_id, 0, [v.x, v.y, v.z]])
	func apply_central_force(v: Vector3) -> void:
		calls.append(["force", peer_id, [v.x, v.y, v.z]])
	func knock(t: float) -> void:
		calls.append(["knock", peer_id, t])
	func _slap() -> void:
		calls.append(["slap", peer_id])
	func _release() -> void:
		calls.append(["release", peer_id])
		grab_target = null


class FakeGame:
	var players_by_peer := {}
	var is_server := true
	var inputs := {}
	var entities := {}
	var hud = null
	var calls: Array = []
	func announce(text: String, big := true) -> void:
		calls.append(["announce", text, big])
	func fx(kind: String, pos: Vector3, size := 1.0) -> void:
		calls.append(["fx", kind, [pos.x, pos.y, pos.z], size])


class FakeCrowd:
	var z := {}
	var lures: Array = []
	var targets: Array = []
	var dance_t := 0.0
	var results: Array = []   # scripted damage() results, in order (empty: 1)
	var calls: Array = []
	func alive() -> int:
		return z.size()
	func damage(id: int, dmg: float, push: Vector2, by: int, how: String, stun := 0.0) -> int:
		calls.append(["damage", id, dmg, [push.x, push.y], by, how, stun])
		return int(results.pop_front()) if not results.is_empty() else 1
	var next_id := 1
	func spawn(k: int, e: Dictionary, hp: float, spd: float) -> int:
		var id := next_id
		next_id += 1
		calls.append(["spawn", k, e.get("kind", ""), e.get("room", -1), hp, spd])
		var ep: Vector2 = e.get("pos", Vector2.ZERO)
		z[id] = {"id": id, "k": k, "hp": hp, "spd": spd, "stuck": 0.0, "far": 0.0, "x": ep.x, "z": ep.y}
		return id
	func blast(p: Vector2, r: float, dmg: float, push: float, by: int, how: String, stun := 0.6) -> Array:
		calls.append(["blast", [p.x, p.y], r, dmg, push, by, how, stun])
		return []
	func kill(id: int, push: Vector2, by: int, how: String, quiet := false) -> void:
		calls.append(["kill", id, [push.x, push.y], by, how, quiet])
		z.erase(id)


class FakeMp:
	var net
	func get_peers() -> Array:
		return net.peers


var log: Array = []
var Net := FakeNet.new()
var game := FakeGame.new()
var crowd := FakeCrowd.new()
var multiplayer := FakeMp.new()
var title := ""


func _init() -> void:
	game.calls = log
	crowd.calls = log
	multiplayer.net = Net


func pname_of(pid: int) -> String:
	return "P%d" % pid


func rpc_id(pid: int, method: String, a = null, b = null, c = null) -> void:
	log.append(["rpc", pid, method, a, b, c])


func _fx_all(method: String, args: Array) -> void:
	log.append(["fx_all", method, args])


func _c_earn(n: int) -> void:
	log.append(["c_earn", n])
"""


## The composite script: game.gd's enum + consts/vars/funcs (spec as _cut.gd's cut()), plus `extra` source text.
func build(who: String, spec: Dictionary, extra := "") -> GDScript:
	var c = Cut.new()
	var body: String = c.cut(PATH, spec)
	var csrc := FileAccess.get_file_as_string(CROWD)
	var crowd := PackedStringArray(["class Crowd:"])
	for l in csrc.split("\n"):
		if l.begins_with("enum {"):
			crowd.append("\t" + l)
	for nm in CROWD_CONSTS:
		var d: String = c.need(Cut.decl(csrc, "const", nm), "crowd.gd const %s" % nm)
		for l in d.split("\n"):
			crowd.append("\t" + l)
	var gsrc := FileAccess.get_file_as_string(PATH)
	var en := ""
	for l in gsrc.split("\n"):
		if l.begins_with("enum { UP"):
			en = l
	c.need(en, "game.gd enum { UP, ... }")
	return c.build(who, ["extends RefCounted", SHIMS, "\n".join(crowd), en, body, extra])


## A FakeP for pid at pos (registered in game.players_by_peer).
static func add_player(m, pid: int, pos := Vector3.ZERO) -> Object:
	var p = _new_p(m)
	p.peer_id = pid
	p.eid = 100 + pid
	p.pname = "P%d" % pid
	p.global_position = pos
	p.calls = m.log   # (one call log, in order)
	m.game.players_by_peer[pid] = p
	return p


static func _new_p(m) -> Object:
	var scr: GDScript = m.get_script()
	return scr.get_script_constant_map()["FakeP"].new()


static func v3(v: Vector3) -> Array:
	return [v.x, v.y, v.z]


static func v2(v: Vector2) -> Array:
	return [v.x, v.y]


## A player state (pl[pid]) as plain JSON: every key, weapons as dicts.
static func pjson(s: Dictionary) -> Dictionary:
	var out := {}
	for k in s:
		var v = s[k]
		if v is Vector2 or v is Vector3:
			v = [v.x, v.y] if v is Vector2 else [v.x, v.y, v.z]
		out[str(k)] = v
	return out
