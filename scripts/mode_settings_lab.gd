extends Node
## <mode>_settings labs (./lab.sh elevator_settings ...; docs/designs/prematch_screen.md 5.1 Batch 3): a
## non-default pre-match setting really changes the game. The mode loads with its defaults; the lab looks at
## the game (probe), puts the lab's values in the pre-match store (what mode.setting() reads on the server),
## reloads the mode the way a level setting's change does (prematch.gd _go: `switching`, the same store), and
## looks again. Passes when mode.setting() returns the new values and the probe shows the change.
## Prints LAB <name> {"ok", "before", "after", "setting", "problems"} (not "fails": check_game.sh greps -i fail).

const Bots = preload("res://scripts/bots.gd")

## lab -> {"set": the values to play, "want": what the probe must show after, "was": ...and before (defaults)}
const LABS := {
	"elevator_settings": {"set": {"floors": 6}, "want": {"floors": 6, "floor_n": 6, "hud_fl": 6}, "was": {"floors": 10}},
	"fire_settings": {"set": {"round_time": 60}, "want": {"clock": 60}, "was": {"clock": 90}},
	"bridge_settings": {"set": {"bots": "off"}, "want": {"bots_on": false}, "was": {"bots_on": true}},
	"tug_settings": {"set": {"rounds": 5, "round_time": 90}, "want": {"wins_needed": 3, "round_time": 90}, "was": {"wins_needed": 2, "round_time": 50}},
	"siege_settings": {"set": {"round_time": 120}, "want": {"clock": 120}, "was": {"clock": 180}},
	"kart_settings": {"set": {"laps": 5, "items": false, "level": 777}, "want": {"laps": 5, "boxes": 0, "box_seed": 777}, "was": {"laps": 3}},
	"paintball_settings": {"set": {"rounds": 5, "round_time": 60}, "want": {"wins_needed": 3, "round_time": 60}, "was": {"wins_needed": 2}},
	"lunch_settings": {"set": {"match_time": 900}, "want": {"clock": 900}, "was": {"clock": 1200}},
	"ltw_settings": {"set": {"gold": "rich"}, "want": {"gold": 120}, "was": {"gold": 60}},
	"tltw_settings": {"set": {"gold": "rich"}, "want": {"gold": 160}, "was": {"gold": 80}},
	"deadline_settings": {"set": {"perks": "fixed", "level": 4242}, "want": {"perk_shuffle": false, "level_seed": 4242}, "was": {"perk_shuffle": true}},
	"floor_is_lava_settings": {"set": {"level": 4242}, "want": {"tower_seed": 4242}},
	"sentai_settings": {"set": {"level": 4242}, "want": {"level_seed": 4242}, "was": {"level_seed": 0}},
	"artillery_settings": {"set": {"hp": 50}, "want": {"hp": 50, "unit_hp": 50}, "was": {"hp": 100}},
}

var game
var _t := 0.0
var _phase := 0          # 0 the default load, 1 reloading, 2 done
var _mode = null         # the mode instance before the reload
var _t_new := 0.0
var m := {}
var f: Array = []


static func handles(lab: String) -> bool:
	return LABS.has(lab)


func _physics_process(dt: float) -> void:
	if game == null or game.mode == null or _phase == 2:
		return
	_t += dt
	var spec: Dictionary = LABS[Net.lab]
	if _phase == 0:
		if _t < 1.0:
			return
		m["before"] = _probe()
		var pm = game.prematch
		for k in spec.set:
			if not pm.store.has_row(k):
				f.append("%s has no %s row" % [game.mode_id, k])
			pm.store.values[k] = spec.set[k]
		_mode = game.mode
		pm.switching = true   # (the reload keeps the store: prematch.gd keeps_plan / before_load)
		game.request_mode(game.mode_id)
		_phase = 1
		_t = 0.0
		return
	if game.mode == _mode or not is_instance_valid(game.mode):
		if _t > 30.0:
			_end("the mode never reloaded")
		return
	game.prematch.switching = false   # (labs have no pre-match screen: begin() never clears it)
	_t_new += dt
	if _t_new < 1.0 or (game.mode_id == "artillery" and not bool(game.mode.get("_started")) and _t_new < 12.0):
		return
	m["after"] = _probe()
	var st := {}
	for k in spec.set:
		st[k] = game.mode.setting(k)
		if not _same(st[k], spec.set[k]):
			f.append("setting(%s) = %s, not %s" % [k, str(st[k]), str(spec.set[k])])
	m["setting"] = st
	for k in spec.get("was", {}):
		if not _same(m.before.get(k), spec.was[k]):
			f.append("default %s = %s, not %s" % [k, str(m.before.get(k)), str(spec.was[k])])
	for k in spec.want:
		if not _same(m.after.get(k), spec.want[k]):
			f.append("%s = %s after, not %s" % [k, str(m.after.get(k)), str(spec.want[k])])
		elif _same(m.before.get(k), spec.want[k]):
			f.append("%s was already %s with the defaults" % [k, str(spec.want[k])])
	_end("")


func _same(a, b) -> bool:
	if (a is int or a is float) and (b is int or b is float):
		return is_equal_approx(float(a), float(b))
	return typeof(a) == typeof(b) and a == b


## What the game is doing, per mode (read from the server's mode).
func _probe() -> Dictionary:
	var md = game.mode
	match game.mode_id:
		"elevator":
			return {"floors": md.floors, "floor_n": md.floor_n, "hud_fl": md.hud().get("elev_fl")}
		"fire", "siege", "lunch":
			return {"clock": ceili(float(md.time_left) / 10.0) * 10}   # (the clock has run a second or so)
		"bridge":
			return {"bots_on": Bots.on()}
		"tug":
			return {"wins_needed": md.wins_needed, "round_time": md.round_time}
		"kart":
			return {"laps": md.laps, "boxes": md.boxes.size(), "box_seed": md.box_seed}
		"paintball":
			return {"wins_needed": md.wins_needed(), "round_time": md.round_time()}
		"ltw":
			return {"gold": roundi(float(md.lanes[0].gold)) if not md.lanes.is_empty() else -1}
		"tltw":
			for s in md.slots:
				if s != null:
					return {"gold": roundi(float(s.gold))}
			return {"gold": -1}
		"deadline":
			return {"perk_shuffle": md.perk_shuffle, "level_seed": md.level_seed}
		"floor_is_lava":
			return {"tower_seed": md.tower_seed}
		"sentai":
			return {"level_seed": md.level_seed}
		"artillery":
			return {"hp": md.opt("hp"), "unit_hp": int(md.units[0].hp) if not md.units.is_empty() else -1}
	return {}


func _end(why: String) -> void:
	if why != "":
		f.append(why)
	_phase = 2
	m["problems"] = f
	m["ok"] = f.is_empty()
	print("LAB %s %s" % [Net.lab, JSON.stringify(m)])
	if not f.is_empty():
		print("FAIL %s: %s" % [Net.lab, "; ".join(PackedStringArray(f))])
	game.get_tree().quit()
