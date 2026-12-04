extends SceneTree
## COSMIC COOKOUT tuning (casino/pinball_sim.gd), headless, no game:
##   godot --headless --path . --script res://tools/pinball_tune.gd -- --games=50 --skill=0.6 [--png=/abs/table.png] [--trace=N]
## Prints bot game scores, feature counts and how long the sim takes; --png draws the table (walls, posts,
## flippers, sensors) with the first --trace=N seconds of ball paths of game 1.

const Sim = preload("res://scripts/lobby/casino/pinball_sim.gd")


func _init() -> void:
	var games := 20
	var skill := 0.6
	var png := ""
	var trace := 20.0
	var seed0 := 1
	var dump := ""
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--games="):
			games = int(a.substr(8))
		elif a.begins_with("--skill="):
			skill = float(a.substr(8))
		elif a.begins_with("--png="):
			png = a.substr(6)
		elif a.begins_with("--trace="):
			trace = float(a.substr(8))
		elif a.begins_with("--seed="):
			seed0 = int(a.substr(7))
		elif a.begins_with("--dump="):
			dump = a.substr(7)
	var scores: Array = []
	var feats := {}
	var ticks := 0
	var t0 := Time.get_ticks_msec()
	var path: Array = []
	for g in games:
		var s = Sim.new()
		var bot = Sim.Bot.new(skill, seed0 * 1000 + g)
		s.new_game(seed0 * 7919 + g * 31)
		var n := 0
		while s.phase != Sim.P_OVER and n < 60 * 60 * 20:
			s.step(bot.bits(s))
			n += 1
			if g == 0 and png != "" and n < int(trace * 60.0):
				for i in Sim.MAX_BALLS:
					if s.bst[i] == 1:
						path.append(Vector2(s.bx[i], s.by[i]))
		ticks += n
		scores.append(s.score)
		for k in s.stats:
			feats[k] = int(feats.get(k, 0)) + int(s.stats[k])
	var ms := Time.get_ticks_msec() - t0
	scores.sort()
	var tot := 0
	for v in scores:
		tot += int(v)
	print("games %d skill %.2f  mean %d  median %d  min %d  max %d" % [games, skill, tot / maxi(1, games), scores[games / 2], scores[0], scores[-1]])
	print("game time avg %.1f s, sim %.2f ms per game-second (%.1fx real time)" % [ticks / 60.0 / games, ms / (ticks / 60.0), (ticks / 60.0 * 1000.0) / maxf(1.0, ms)])
	var fs := {}
	for k in feats:
		fs[k] = snappedf(float(feats[k]) / games, 0.01)
	print("per game: ", fs)
	print("scores: ", scores)
	if png != "":
		_draw(png, path)
	if dump != "":
		var f := FileAccess.open(dump, FileAccess.WRITE)
		f.store_string("\n".join(scores.map(func(v): return str(v))))
	quit()


func _draw(file: String, path: Array) -> void:
	var sc := 900.0
	var img := Image.create(int(Sim.W * sc) + 20, int(Sim.H * sc) + 20, false, Image.FORMAT_RGB8)
	img.fill(Color(0.05, 0.05, 0.12))
	var to := func(x: float, y: float) -> Vector2i: return Vector2i(int(x * sc) + 10, int((Sim.H - y) * sc) + 10)
	var segs: PackedFloat64Array = Sim.segs
	for i in segs.size() / 7:
		var o := i * 7
		var col := Color.WHITE
		match int(segs[o + 5]):
			1: col = Color(0.9, 0.9, 0.6)
			2: col = Color(1, 0.3, 0.3)
			3: col = Color(0.3, 1, 0.3)
		_line(img, to.call(segs[o], segs[o + 1]), to.call(segs[o + 2], segs[o + 3]), col)
	var circs: PackedFloat64Array = Sim.circs
	for j in circs.size() / 5:
		var o := j * 5
		_circle(img, to.call(circs[o], circs[o + 1]), int(circs[o + 2] * sc), Color(1, 0.6, 0.2) if circs[o + 4] >= 0 else Color(0.8, 0.8, 0.8))
	for sd in Sim.SENSORS:
		_circle(img, to.call(sd[0], sd[1]), int(sd[2] * sc), Color(0.3, 0.5, 1))
	for d in Sim.DROPS:
		_line(img, to.call(d - Sim.DROP_HW, Sim.DROP_Y), to.call(d + Sim.DROP_HW, Sim.DROP_Y), Color(1, 0.2, 0.8))
	for s in 2:
		for a in [Sim.FL_REST, Sim.FL_UP]:
			_line(img, to.call(Sim.PIVOTS[s].x, Sim.PIVOTS[s].y), to.call(Sim.flip_tip(s, a).x, Sim.flip_tip(s, a).y), Color(1, 1, 0) if a == Sim.FL_REST else Color(0.5, 0.5, 0))
	for l in Sim.LAMPS:
		_circle(img, to.call(l[1], l[2]), 3, Sim.LAMP_COLS[l[3]])
	for p in path:
		var q: Vector2i = to.call(p.x, p.y)
		if q.x >= 0 and q.y >= 0 and q.x < img.get_width() and q.y < img.get_height():
			img.set_pixelv(q, Color(0.2, 1.0, 0.9))
	img.save_png(file)
	print("png ", file)


func _line(img: Image, a: Vector2i, b: Vector2i, c: Color) -> void:
	var n := maxi(absi(b.x - a.x), absi(b.y - a.y)) + 1
	for k in n + 1:
		var p := Vector2(a).lerp(Vector2(b), float(k) / n)
		var q := Vector2i(p.round())
		if q.x >= 0 and q.y >= 0 and q.x < img.get_width() and q.y < img.get_height():
			img.set_pixelv(q, c)


func _circle(img: Image, c: Vector2i, r: int, col: Color) -> void:
	r = maxi(r, 1)
	for k in 64:
		var a := TAU * k / 64.0
		var q := c + Vector2i(int(cos(a) * r), int(sin(a) * r))
		if q.x >= 0 and q.y >= 0 and q.x < img.get_width() and q.y < img.get_height():
			img.set_pixelv(q, col)
