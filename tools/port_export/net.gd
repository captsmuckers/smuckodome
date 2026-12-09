extends RefCounted
## Golden cases: Core/Net (C#: port/core/Net, tests: port/tests/Net).
##   press_track: scripts/press_track.gd step() sequences -> packed_pc / packed_d after every step.

const PressTrack = preload("res://scripts/press_track.gd")


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 4401
	var items: Array = []
	# Hand-written edges: taps, holds past 255 frames (saturation), counters wrapping past 15, rotate's two bits (96).
	var fixed := [
		[], [0], [2], [2, 0, 2, 0, 2], [4, 4, 4, 0, 4], [8, 0, 8, 0], [1, 1, 0, 1], [32], [64], [96], [32, 64, 0, 64],
		[6, 6, 2, 0, 4], [127, 0, 127], [255, 0, 255, 0],
	]
	var hold_g: Array = []
	for i in 300:
		hold_g.append(2)
	fixed.append(hold_g)
	var hold_t: Array = []
	for i in 270:
		hold_t.append(6 if i < 260 else 4)
	fixed.append(hold_t)
	var wrap: Array = []
	for i in 40:
		wrap.append(15 if i % 2 == 0 else 0)
	fixed.append(wrap)
	var rot: Array = []
	for i in 40:
		rot.append([32, 0, 64, 96, 0][i % 5])
	fixed.append(rot)
	var seqs: Array = fixed.duplicate()
	for k in 300:
		var n := g.randi_range(1, 80)
		var seq: Array = []
		var b := 0
		for i in n:
			if g.randf() < 0.35:   # change some bits, keep the rest held (holds + taps)
				b = b ^ g.randi_range(0, 127)
			seq.append(b)
		seqs.append(seq)
	for k in seqs.size():
		var t = PressTrack.new()
		var pcs: Array = []
		var ds: Array = []
		for b in seqs[k]:
			t.step(b)
			pcs.append(t.packed_pc())
			ds.append(t.packed_d())
		items.append({"id": "press#%d (%d steps)" % [k, seqs[k].size()], "in": {"steps": seqs[k]},
			"out": {"packed_pc": pcs, "packed_d": ds, "final_pc": t.packed_pc(), "final_d": t.packed_d()}})
	w.write_case("press_track", "scripts/press_track.gd", items)
