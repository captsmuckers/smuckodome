extends RefCounted
## P4-KART-01, area kart_rows (card P4-KART-05 BoxRows): track.gd:421-587, the seeded item-box rows, on the REAL
## track scripts (tools/port_export/_kart_load.gd).
##   gen:     gen_rows(s) for seeds 1..40 and six large seeds on every track: rows, flip, tries, fallback, why; then
##            apply_rows(s): the box rows, the curb flips and box_spots() after it.
##   check:   every track: _row_s of the classic rows, check_rows on the classic rows (as "full" rows, no flips),
##            _row_ok of every row candidate as "full" / "stagger" / "split" / "mouth", _cans_fit and _can_ok of every
##            trash can on both curbs against the classic rows, apply_rows(0) leaving the classic rows.
##   procgen: kart_race.gd:3168-3240 --lab=kart_procgen's numbers per track over 200 seeds (fallbacks, why, rerolls,
##            distinct layouts, layout hashes, rows used, patterns, cans flipped).

const L = preload("res://tools/port_export/_kart_load.gd")
const Seeded = preload("res://scripts/procgen/seeded.gd")
const SRC := "scripts/modes/kart/track.gd"
const BIG := [1000, 4242, 77777, 123456, 9999999, 2147483646]


func run(w) -> void:
	var ld = L.new()
	if not ld.prepare():
		printerr("kart_rows: " + ld.err)
		w.failed = true
		return
	var gen: Array = []
	var check: Array = []
	var proc: Array = []
	for id in L.IDS:
		var probe = ld.track(id)
		if probe == null:
			printerr("kart_rows: " + ld.err)
			w.failed = true
			return
		var seeds: Array = range(1, 41) + BIG
		for s in seeds:
			var t = ld.track(id)
			var g: Dictionary = t.gen_rows(s)
			t.apply_rows(s)
			gen.append({"id": "%s s=%d" % [id, s], "in": {"track": id, "seed": s},
				"out": {"rows": g.rows, "flip": g.flip, "tries": g.tries, "fallback": g.fallback, "why": g.why,
					"applied_rows": t.box_rows, "applied_flip": t.curb_flip, "box_spots": L.j(t.box_spots())}})
		check.append({"id": id, "in": {"track": id}, "out": _check(ld.track(id))})
		proc.append({"id": id, "in": {"track": id, "seeds": 200}, "out": _procgen(ld.track(id), 200)})
	w.write_case("gen", SRC, gen)
	w.write_case("check", SRC, check)
	w.write_case("procgen", "scripts/modes/kart_race.gd", proc)


func _check(t) -> Dictionary:
	var classic: Array = t.box_rows.duplicate(true)
	var full: Array = classic.map(func(r): return r + ["full", 0])
	var row_s: Array = []
	for r in full:
		row_s.append(t._row_s(r))
	var cands: Array = []
	for c in t.row_cands:
		var one := {}
		for pat in ["full", "stagger", "split", "mouth"]:
			var side := int(c[3]) if pat == "mouth" else 0
			one[pat] = t._row_ok([c[0], c[1], c[2], pat, side if side != 0 else 1])
		cands.append(one)
	var cans: Array = []
	for k in t.curb_props.size():
		cans.append([t._can_ok(k, false, full), t._can_ok(k, true, full)])
	t.apply_rows(0)
	return {"row_s": row_s, "classic_check": t.check_rows(full, []), "cands": cands, "cans": cans,
		"cans_fit": t._cans_fit(full), "seed0_rows": t.box_rows, "seed0_flip": t.curb_flip}


func _procgen(t, n_seeds: int) -> Dictionary:
	var falls := 0
	var rerolls := 0
	var seen := {}
	var hashes: Array = []
	var used := {}
	var pats := {}
	var flips := 0
	var why := {}
	var bad := 0
	for s in range(1, n_seeds + 1):
		var g: Dictionary = t.gen_rows(s)
		rerolls += int(g.tries) - 1
		if bool(g.fallback):
			falls += 1
			why[str(g.why)] = int(why.get(str(g.why), 0)) + 1
			hashes.append("")
			continue
		var h := Seeded.layout_hash([g.rows, g.flip])
		hashes.append(h)
		seen[h] = true
		if t.check_rows(g.rows, g.flip) != "":
			bad += 1
		for row in g.rows:
			var key := "%d-%d" % [row[0], row[1]]
			used[key] = int(used.get(key, 0)) + 1
			pats[row[3]] = int(pats.get(row[3], 0)) + 1
		for f in g.flip:
			flips += 1 if f else 0
	return {"fallbacks": falls, "fallback_why": why, "rerolls": rerolls, "failed_validator": bad, "distinct": seen.size(),
		"hashes": hashes, "rows_used": used, "patterns": pats, "flips": flips}
