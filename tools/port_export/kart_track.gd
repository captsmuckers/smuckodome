extends RefCounted
## P4-KART-01, area kart_track (cards P4-KART-02 KartTrack, 03 / 04 TrackData): the 12 Cul-de-sac Cup tracks as
## data and the track.gd queries, from the REAL scripts (tools/port_export/_kart_load.gd).
##   tracks:   every track after setup(): define()'s data (waypoints, checkpoints, rows, row candidates, shortcuts,
##             curb props, water / pads / crossers / keep_away, fall_y, offroad...), cum, lap_len, the auto pads;
##             park also its heightmap h and road profile prof_tab.
##   queries:  160 seeded probe points per track over its extent + 30 m, plus points round every pad: road_dist,
##             shortcut_dist, ground_h, is_water, no_grass, on_pad (at the ground + 0.42 and 3 m above).
##   geometry: dir_at / yaw_of for every waypoint, row_center / row_right of every classic row, grid_pos 0..19 with
##             2 and 4 columns and grid_slots, chevron_arms of every pad, check_pad_arrows, box_spots, the curb
##             props' spots (_can_pos) on both curbs, kit tracks' extent.

const L = preload("res://tools/port_export/_kart_load.gd")
const SRC := "scripts/modes/kart/track.gd"


func run(w) -> void:
	var ld = L.new()
	if not ld.prepare():
		printerr("kart_track: " + ld.err)
		w.failed = true
		return
	var tracks: Array = []
	var queries: Array = []
	var geo: Array = []
	for id in L.IDS:
		var t = ld.track(id)
		if t == null:
			printerr("kart_track: " + ld.err)
			w.failed = true
			return
		tracks.append({"id": id, "in": {"track": id}, "out": _data(t)})
		queries.append({"id": id, "in": {"track": id}, "out": _queries(t)})
		geo.append({"id": id, "in": {"track": id}, "out": _geometry(t)})
	w.write_case("tracks", SRC, tracks)
	w.write_case("queries", SRC, queries)
	w.write_case("geometry", SRC, geo)


func _data(t) -> Dictionary:
	var o := {"id": t.id, "title": t.title, "blurb": t.blurb, "W": t.W, "wp": L.j(t.wp), "cum": t.cum, "lap_len": t.lap_len,
		"cps": t.cps, "box_rows": t.box_rows, "box_n": t.box_n, "row_cands": t.row_cands, "shortcuts": L.j(t.shortcuts),
		"curb_props": t.curb_props, "fall_y": t.fall_y, "offroad": t.offroad, "grid_cols": t.grid_cols, "pads": L.j(t.pads),
		"night": t.night, "keep_away": L.j(t.keep_away())}
	o["water"] = L.j(t.water) if "water" in t else []
	o["crossers"] = L.j(t.crossers) if "crossers" in t else []
	o["lava"] = t.lava if "lava" in t else false
	if t.id == "park":
		o["h"] = L.j(t.h)
		o["prof_tab"] = L.j(t.prof_tab)
	return o


func _extent(t) -> Rect2:
	var r := Rect2(t.wp[0], Vector2.ZERO)
	for p in t.wp:
		r = r.expand(p)
	for sc in t.shortcuts:
		for p in sc.pts:
			r = r.expand(p)
	return r.grow(30.0)


func _probe(t, p: Vector2) -> Dictionary:
	var gh: float = t.ground_h(p)
	return {"p": L.v2(p), "road": t.road_dist(p), "short": t.shortcut_dist(p), "gh": gh, "water": t.is_water(p),
		"nograss": t.no_grass(p), "pad": t.on_pad(p, gh + 0.42), "pad_high": t.on_pad(p, gh + 3.0)}


func _queries(t) -> Array:
	var g := RandomNumberGenerator.new()
	g.seed = 9100 + L.IDS.find(t.id)
	var e := _extent(t)
	var out: Array = []
	for k in 160:
		out.append(_probe(t, Vector2(g.randf_range(e.position.x, e.end.x), g.randf_range(e.position.y, e.end.y))))
	for pd in t.pads:   # round every pad: in, at the edges, just out
		var c: Vector2 = pd[0]
		var d: Vector2 = pd[1]
		var r := Vector2(-d.y, d.x)
		for off in [Vector2.ZERO, d * 1.9, d * 2.2, r * 1.85, r * 1.95, d * -2.1 + r * 1.0]:
			out.append(_probe(t, c + off))
	return out


func _geometry(t) -> Dictionary:
	var dirs: Array = []
	for i in t.wp.size():
		var d: Vector2 = t.dir_at(i)
		dirs.append([L.v2(d), t.yaw_of(d)])
	var rows: Array = []
	for row in t.box_rows:
		rows.append([L.v2(t.row_center(row)), L.v2(t.row_right(row))])
	var grids := {}
	for cols in [2, 4]:
		t.grid_cols = cols
		var gs: Array = []
		for i in 20:
			gs.append(L.v3(t.grid_pos(i)))
		grids[str(cols)] = {"pos": gs, "slots": t.grid_slots()}
	t.grid_cols = 2
	var arms: Array = []
	for pd in t.pads:
		arms.append(L.j(t.chevron_arms(pd)))
	var cans: Array = []
	for k in t.curb_props.size():
		cans.append([L.v2(t._can_pos(k, false)), L.v2(t._can_pos(k, true))])
	var o := {"dirs": dirs, "rows": rows, "grid": grids, "arms": arms, "pad_check": t.check_pad_arrows(),
		"box_spots": L.j(t.box_spots()), "cans": cans}
	if t.has_method("extent"):
		o["extent"] = L.j(t.extent())
	return o
