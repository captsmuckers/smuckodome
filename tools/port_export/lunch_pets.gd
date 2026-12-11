extends "res://tools/port_export/lunch_world.gd"
## P4-LW-01, area lunch_pets (cards P4-LW-21 pets, 22 jungle): scripts/modes/lunch_wars.gd 6188-6592 (WOOF WES's pets:
## BISCUIT, summons, their AI, FETCH! / HEEL / GOOD BOY! / GOOD AS NEW / THE WHOLE STREET'S DOGS, the HUD card,
## wrecks) and 6593-6800 (the jungle: GARDEN GNOMES, the WASP NEST, the ICE CREAM TRUCK: spawns, anger, resets,
## stings and slams, the rewards). The same fake world as lunch_world.gd with _toys_tick (the pets and camps tick
## inside it) and the real pet / camp functions in place of its shims; server_start keeps _camps_setup; a camp toy's
## spawn is a typed record (its look is Unity's).
##   pets:   scripted sessions with WES (team 0, the host): BISCUIT's spawn, follow / bite / heel / guard / fetch,
##           treats and the whistle, raising wrecks and ALLEY CATS, the cap, the ult (BIG BISCUIT, dogs), naps,
##           the card, WES leaving.
##   jungle: camps coming up (2:00, the truck 8:00), anger and resets, gnome fights, wasp stings, truck slams,
##           clears and their rewards (LEMONADE, SUGAR RUSH), the back timers, pets vs camps.

const PET_FUNCS := ["_toys_tick", "is_wes", "truck_up", "_camp_for", "_in_box",
	# 21 pets
	"_pets_of", "_pets_tick", "_biscuit_stats", "_spawn_biscuit", "_swap_biscuit", "_pet_gone", "_summon", "_pet_ids", "_pet_tick", "_pet_near",
	"pet_fetch", "pet_heel", "pet_treat", "pet_raise", "pet_ult", "pet_card", "wrecks_near",
	# 22 jungle
	"_camps_setup", "_spawn_camp_toy", "_camps_tick", "_camp_cleared", "_camp_aggro", "_camp_tick"]
const PET_CONSTS := ["PET_BISCUIT", "PET_BIG", "PET_DOG", "PET_CAT", "PET_MAX", "CAMP_FIRST", "TRUCK_FIRST", "TRUCK_BACK", "TRUCK_POS", "GNOME",
	"BIG_GNOME", "NEST", "TRUCK", "RUSH_T"]
const PET_VARS := ["pets", "camps", "truck_n"]
const PET_SWAPS := {
	"_spawn_camp_toy": [["\"parts\": _camp_parts(u), ", ""],
		["var e = game.spawn(\"prop\", Vector3(at.x, u.size.y * 0.5 + 0.05, at.z), d)", "var e = game.spawn_camp(ci, u, Vector3(at.x, u.size.y * 0.5 + 0.05, at.z))"]],
	"_camp_cleared": [["OS.has_environment(\"LW_DEBUG\")", "false"]],
}
const CUT_SHIMS := ["""func wrecks_near(_pos: Vector3, _r: float) -> int:
	return 0
""", """# ---- pets and camps (LW-21 / 22): the sessions have none
func _pet_gone(_d: Dictionary) -> void:
	game.rec(["pet_gone"])

func _camp_aggro(_ci: int, _by: int) -> void:
	game.rec(["camp_aggro"])
"""]


func run(w) -> void:
	DirAccess.make_dir_recursive_absolute(DIR)
	var isrc := FileAccess.get_file_as_string("res://scripts/modes/lunch_items.gd")
	var hsrc := FileAccess.get_file_as_string("res://scripts/modes/lunch_heroes.gd")
	var f := FileAccess.open(DIR.path_join("lunch_items.gd"), FileAccess.WRITE)
	f.store_string(isrc)
	f.close()
	f = FileAccess.open(DIR.path_join("lunch_heroes.gd"), FileAccess.WRITE)
	f.store_string(hsrc.replace("Net.is_bot(", "m.net_is_bot(").replace("res://scripts/modes/lunch_items.gd", DIR.path_join("lunch_items.gd")))
	f.close()
	heroes_scr = load(DIR.path_join("lunch_heroes.gd"))
	items_scr = load(DIR.path_join("lunch_items.gd"))
	var shims: String = SHIMS
	for c in CUT_SHIMS:
		if not c in shims:
			printerr("lunch_pets: lunch_world.gd's shims changed shape")
			w.failed = true
			return
		shims = shims.replace(c, "")
	var swaps: Dictionary = SWAPS.duplicate(true)
	swaps["server_start"] = (swaps["server_start"] as Array).filter(func(x): return x[0] != "\t_camps_setup()\n")
	for k in PET_SWAPS:
		swaps[k] = PET_SWAPS[k]
	var cut = Cut.new()
	var pieces: Array = [shims, cut.cut(LW, {"consts": CONSTS + PET_CONSTS, "vars": VARS + PET_VARS, "funcs": FUNCS + PET_FUNCS, "swaps": swaps})]
	scr = cut.build("lunch_pets", pieces)
	if scr == null or heroes_scr == null:
		w.failed = true
		return
	w.write_case("pets", SRC, _case_pets())
	w.write_case("jungle", SRC, _case_jungle())
	w.write_case("probes", SRC, _case_probes())
	scr = null
	heroes_scr = null
	items_scr = null


static func _pj(x):
	if x is Dictionary:
		var o := {}
		for k in x:
			o[str(k)] = _pj(x[k])
		return o
	return _jv(x)


func _snap(o) -> Dictionary:
	var s := super._snap(o)
	var pt := {}
	for pid in o.pets:
		pt[str(pid)] = _pj(o.pets[pid])
	s["pets"] = pt
	s["camps"] = _pj(o.camps)
	s["truck_n"] = o.truck_n.duplicate()
	s["rush_until"] = o.rush_until.duplicate()
	var buffs := {}
	for pid in o.heroes.k:
		buffs[str(pid)] = _jv(o.heroes.k[pid].buffs)
	s["buffs"] = buffs
	return s


func _op(o, op: Array):
	match str(op[0]):
		"toys_tick":
			o._clock += float(op[1])
			o._toys_tick(float(op[1]))
			o._later_tick()
			return null
		"pets_tick":
			o._pets_tick()
			return null
		"camps_tick":
			o._camps_tick(float(op[1]))
			return null
		"pet_card":
			return o.pet_card(int(op[1]))
		"wrecks_near":
			return o.wrecks_near(_v3(op[1]), float(op[2]))
		"heel":
			o.pet_heel(int(op[1]))
			return null
		"truck_up":
			return o.truck_up()
		"bis_hurt":   # pid, dmg, by team, by pid: BISCUIT takes it
			return o._hurt_toy(int(o._pets_of(int(op[1])).bis), float(op[2]), int(op[3]), int(op[4]))
		"bis_hp_frac":   # pid, share of max HP
			var bd: Dictionary = o.toys[int(o._pets_of(int(op[1])).bis)]
			bd.hp = bd.max * float(op[2])
			return null
		"camp_kill":   # ci, by team, by pid: every toy of the camp breaks
			for id in (o.camps[int(op[1])].ids as Array).duplicate():
				o._hurt_toy(int(id), 99999.0, int(op[2]), int(op[3]))
			return null
		"leave":   # a kid's body goes (WES leaving: his pets go with him)
			var b = _p(o, op[1])
			o.game.despawn(b.eid)
			return null
	return super._op(o, op)


func _case_pets() -> Array:
	var out: Array = []
	# WES is the host (1, RED); the foes are BLUE toys and kids.
	var ops: Array = [["hero", 1, 7], ["hero", 2, 2], ["hero", -4, 0], ["xp", 1, 3000.0], ["learn", 1], ["clock", 200.0],
		["move", ["b", 1], [-10.0, 0.9, 30.0]], ["move", ["b", 2], [0.0, 0.9, 40.0]], ["move", ["b", -4], [10.0, 0.9, 40.0]], ["pets_tick"],
		["pet_card", 1], ["pet_card", 2], ["toys_tick", 0.1], ["toys_tick", 0.1],
		# follow: behind WES; far away: back fast
		["move", ["toy", -1], [-10.0, 0.4, 36.0]], ["toys_tick", 0.1], ["move", ["toy", -1], [-10.0, 0.4, 50.0]], ["toys_tick", 0.1],
		# an enemy toy near WES: bite it; WES hit by a kid: go for that kid; WES's own target
		["move", ["toy", 0], [-9.0, 0.4, 31.0]], ["toy", 1, 2, 0, [-8.5, 0, 31.5], 0, 0], ["toys_tick", 0.1], ["toys_tick", 0.5], ["toys_tick", 0.5],
		["move", ["b", 2], [-7.0, 0.9, 29.0]], ["hit_kid", 1, 10.0, 1, 2], ["toys_tick", 0.1], ["toys_tick", 0.5],
		["input", 1, [1.0, -0.1, 0.0]],
		# FETCH! a kid (the charge, the delayed bite), HEEL, FETCH! nothing (guard the spot), GOOD BOY!
		["cast", 1, 0, null, 2], ["later_tick", 0.5], ["toys_tick", 0.1], ["cast", 1, 0, null, null], ["heel", 1], ["toys_tick", 0.1],
		["clock", 260.0], ["cast", 1, 0, [-4.0, 0, 30.0], null], ["toys_tick", 0.1], ["toy", 1, 2, 0, [-4.5, 0, 31.0], 0, 0], ["toys_tick", 0.1],
		["hurt_toy", 0, 60.0, 1, 2], ["kid_set", 1, "en", 100.0], ["cast", 1, 1, null, null], ["toys_tick", 0.1], ["pet_card", 1],
		# GOOD AS NEW: wrecks near (raise them), none (2 ALLEY CATS); the cap of 6
		["toy", 1, 0, -1, [-11.0, 0, 30.0], 0, 0], ["kill_toy", -1, 0, 1, true], ["toy", 1, 2, 0, [-12.0, 0, 30.0], 0, 0], ["kill_toy", -1, 0, 1, true],
		["wrecks_near", [-10.0, 0, 30.0], 8.0], ["kid_set", 1, "en", 100.0], ["cast", 1, 2, null, null], ["clock", 300.0], ["kid_set", 1, "en", 100.0],
		["cast", 1, 2, null, null], ["clock", 330.0], ["kid_set", 1, "en", 100.0], ["cast", 1, 2, null, null], ["clock", 360.0], ["kid_set", 1, "en", 100.0],
		["cast", 1, 2, null, null], ["pet_card", 1], ["toys_tick", 0.1],
		# the ult: BIG BISCUIT and dogs on a kid; the shrink back
		["kid_set", 1, "en", 100.0], ["cast", 1, 3, null, 2], ["toys_tick", 0.1], ["toys_tick", 0.5], ["pet_card", 1], ["clock", 400.0], ["pets_tick"],
		["toys_tick", 0.1], ["pet_card", 1],
		# BISCUIT breaks: the nap, the WHISTLE, back
		["bis_hurt", 1, 9999.0, 1, 2], ["pet_card", 1], ["clock", 420.0], ["kid_set", 1, "en", 100.0], ["cast", 1, 1, null, null], ["pet_card", 1],
		["pets_tick"], ["clock", 425.0],
		["pets_tick"], ["pet_card", 1],
		# old wrecks fade; WES leaves: his pets go
		["clock", 440.0], ["pets_tick"], ["leave", 1], ["pets_tick"]]
	out.append(_session("wes", 91, 3, PEOPLE, ops))
	return out


func _case_jungle() -> Array:
	var out: Array = []
	var ops: Array = [["hero", 1, 0], ["hero", 2, 2], ["hero", -1, 7], ["hero", -4, 1], ["clock", 100.0], ["camps_tick", 0.1], ["clock", 120.0],
		["camps_tick", 0.1], ["toys_tick", 0.1],
		# RED gnomes at (-22.5, -9.8): the host hits one (anger), they chase him; he walks off 7 m: they go home and heal
		["move", ["b", 1], [-21.0, 0.9, -9.0]], ["hit_toy", 0, 30.0, 0, 1, [-21.0, 0.9, -9.0], false], ["toys_tick", 0.1], ["toys_tick", 0.5],
		["move", ["toy", 0], [-21.5, 0.4, -9.2]], ["toys_tick", 0.5], ["toys_tick", 0.5], ["move", ["b", 1], [-10.0, 0.9, 5.0]], ["toys_tick", 0.5],
		["move", ["toy", 0], [-30.0, 0.4, -9.0]], ["hit_toy", 0, 5.0, 0, 1, [-21.0, 0.9, -9.0], false], ["toys_tick", 0.5], ["toys_tick", 1.0],
		# the RED wasp nest at (-10, -11.8): stings everyone near, the pets too
		["move", ["b", -1], [-10.5, 0.9, -10.0]], ["pets_tick"], ["move", ["b", 1], [-9.0, 0.9, -11.0]], ["hit_toy", 3, 20.0, 0, 1, [-9.0, 0.9, -11.0], false],
		["toys_tick", 0.1], ["toys_tick", 1.0], ["toys_tick", 1.0],
		# clears: the gnomes by RED (no reward but gold / XP per toy), the nest by RED (LEMONADE near)
		["camp_kill", 0, 0, 1], ["camps_tick", 0.1], ["camps_tick", 0.1], ["camp_kill", 1, 0, 1], ["camps_tick", 0.1], ["camps_tick", 0.1],
		["camp_kill", 2, 1, -4], ["camps_tick", 0.1],
		# the truck (8:00): a slam, then BLUE beats it (SUGAR RUSH, gold and XP to the team)
		["clock", 480.0], ["camps_tick", 0.1], ["move", ["b", 2], [1.0, 0.9, -8.0]], ["move", ["b", -4], [-1.5, 0.9, -9.5]],
		["hit_toy", -1, 50.0, 1, 2, [1.0, 0.9, -8.0], false], ["toys_tick", 0.1], ["toys_tick", 4.0], ["hurt_toy", -1, 99999.0, 1, 2], ["camps_tick", 0.1],
		["camps_tick", 0.1], ["truck_up"],
		# back timers: gnomes 60 s, nest 120 s, truck 5:00
		["clock", 700.0], ["camps_tick", 0.1], ["clock", 1000.0], ["camps_tick", 0.1]]
	out.append(_session("camps", 92, 3, PEOPLE, ops))
	return out


## One exact situation per threshold the sessions above don't pin (the pets' AI and abilities, the camps).
func _case_probes() -> Array:
	var out: Array = []
	var ops: Array = [["hero", 1, 7], ["hero", 2, 2], ["hero", -4, 0], ["hero", -1, 1], ["xp", 1, 3000.0], ["learn", 1], ["clock", 200.0],
		["move", ["b", 1], [-10.0, 0.9, 30.0]], ["move", ["b", 2], [20.0, 0.9, 40.0]], ["move", ["b", -4], [25.0, 0.9, 40.0]], ["move", ["b", -5], [30.0, 0.9, 40.0]],
		["move", ["b", -1], [-30.0, 0.9, 40.0]], ["move", ["b", -2], [-35.0, 0.9, 40.0]], ["pets_tick"],
		# 17 m off (not "far"); 1.2 m from the spot behind WES; HEEL 0.3 m from him; a crawl at 0.3 m/s
		["move", ["toy", 0], [-10.0, 0.4, 47.0]], ["toys_tick", 0.1], ["move", ["toy", 0], [-10.0, 0.4, 33.7]], ["toys_tick", 0.1],
		["heel", 1], ["move", ["toy", 0], [-10.3, 0.4, 30.0]], ["toys_tick", 0.1], ["clock", 205.0], ["move", ["toy", 0], [-10.0, 0.4, 38.0]],
		["vel", ["toy", 0], [0.3, 0.0, 0.0]], ["toys_tick", 0.1], ["vel", ["toy", 0], [0.0, 0.0, 0.0]], ["move", ["toy", 0], [-10.3, 0.4, 30.0]],
		# a kid hit WES 2.5 s ago
		["move", ["b", -4], [-12.0, 0.9, 30.0]], ["hit_kid", 1, 10.0, 1, -4], ["clock", 207.5], ["toys_tick", 0.0], ["move", ["b", -4], [25.0, 0.9, 40.0]],
		# FETCH! with nothing there: guard; a toy 4.5 m from the spot
		["clock", 210.0], ["kid_set", 1, "en", 100.0], ["input", 1, [1.0, -0.1, 0.0]], ["cast", 1, 0, [-4.0, 0, 30.0], null],
		["toy", 1, 2, 0, [-4.0, 0, 34.5], 0, 0], ["toys_tick", 0.1], ["kill_toy", -1, 0, 0, false],
		# FETCH! a kid 6 m off: the bite lands 0.5 s later
		["clock", 230.0], ["move", ["b", -4], [-4.3, 0.9, 30.0]], ["kid_set", 1, "en", 100.0], ["cast", 1, 0, null, -4], ["later_tick", 0.55],
		["move", ["b", -4], [25.0, 0.9, 40.0]], ["clock", 240.0],
		# 2 ALLEY CATS, one 7 m off; GOOD BOY! (frenzy), then a bite on a toy next to BISCUIT
		["kid_set", 1, "en", 100.0], ["cast", 1, 2, null, null], ["move", ["toy", -1], [-3.0, 0.2, 30.0]], ["kid_set", 1, "en", 100.0], ["cast", 1, 1, null, null],
		["toy", 1, 2, 0, [-9.8, 0, 30.0], 0, 0], ["toys_tick", 0.1], ["toys_tick", 0.1], ["kill_toy", -1, 0, 0, false],
		# BISCUIT at 5% HP, the ult on a kid next to him (BIG BISCUIT knocks), the card at 55.5%
		["bis_hp_frac", 1, 0.05], ["clock", 300.0], ["move", ["b", -5], [-9.5, 0.9, 30.5]], ["kid_set", 1, "en", 100.0], ["cast", 1, 3, null, -5],
		["toys_tick", 0.1], ["toys_tick", 0.5], ["bis_hp_frac", 1, 0.555], ["pet_card", 1],
		# a wreck 8.5 s old
		["toy", 1, 2, 0, [-30.0, 0, 50.0], 0, 0], ["kill_toy", -1, 0, 1, true], ["clock", 308.9], ["pets_tick"]]
	out.append(_session("pets", 93, 3, PEOPLE, ops))
	var ops2: Array = [["hero", 1, 0], ["hero", 2, 2], ["hero", -1, 7], ["hero", -4, 1], ["clock", 120.0], ["camps_tick", 0.1],
		["move", ["b", 1], [0.0, 0.9, 40.0]], ["move", ["b", -1], [0.0, 0.9, 42.0]], ["move", ["b", 2], [20.0, 0.9, 40.0]], ["move", ["b", -4], [25.0, 0.9, 40.0]],
		["move", ["b", -5], [30.0, 0.9, 40.0]], ["move", ["b", -2], [-35.0, 0.9, 40.0]],
		# a calm gnome 0.3 m from home; an angry one with a kid 6.5 m off (7 m from home); a kid 1.75 m from a gnome
		["move", ["toy", 0], [-23.1, 0.4, -9.3]], ["toys_tick", 0.1], ["move", ["toy", 0], [-23.4, 0.4, -9.3]],
		["move", ["b", 1], [-16.9, 0.9, -9.3]], ["hit_toy", 0, 1.0, 0, 1, [-16.9, 0.9, -9.3], false], ["toys_tick", 0.1],
		["move", ["b", 1], [-19.85, 0.9, -9.3]], ["toys_tick", 0.6],
		# the nest: a kid 3.5 m off (no sting); one 2.5 m off and one 3.4 m off (both stung)
		["move", ["b", 1], [-6.5, 0.9, -11.8]], ["hit_toy", 3, 1.0, 0, 1, [-6.5, 0.9, -11.8], false], ["toys_tick", 0.6], ["toys_tick", 0.1],
		["move", ["b", 1], [-7.5, 0.9, -11.8]], ["move", ["b", -1], [-10.0, 0.9, -8.4]], ["toys_tick", 1.0],
		# the nest cleared by RED with a kid 14 m off: LEMONADE
		["move", ["b", 1], [0.0, 0.9, 40.0]], ["move", ["b", -1], [4.0, 0.9, -11.8]], ["camp_kill", 1, 0, 1], ["camps_tick", 0.1]]
	out.append(_session("camps", 94, 3, PEOPLE, ops2))
	return out
