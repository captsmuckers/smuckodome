extends SceneTree
## Records Big Rick's pose -> mouth / head / hand / lap offsets from the real rig (games/big_rick/rick.gd) for Core
## (PHASE4 P4-BR-01 / BR-15). Rick at the origin, yaw 0 (forward +Z). For each pose: a fresh-settled idle (150 steps),
## then the pose for 150 steps at 1/60 (the procedure of the boss_mouth_reach lab, game.gd:2297-2305) -> "settled";
## then 240 more steps -> mean / min / max (the clip and the drunk sway keep moving).
const Rick = preload("res://games/big_rick/rick.gd")

func _v(v: Vector3) -> Array:
	return [snappedf(v.x, 0.0001), snappedf(v.y, 0.0001), snappedf(v.z, 0.0001)]

func _initialize() -> void:
	var out := {"source": "games/big_rick/rick.gd (model %s, H %.1f, STRETCH %s)" % [Rick.MODEL, Rick.H, str(Rick.STRETCH)],
		"frame": "Rick's root at the origin, yaw 0, forward +Z (Godot axes, metres)",
		"procedure": "idle 150 steps, then the pose 150 steps at dt 1/60 = settled; then 240 more steps = mean/min/max",
		"pose_names": Rick.POSE_NAMES, "poses": {}}
	var root := Node3D.new()
	get_root().add_child(root)
	var skel_ok := false
	for n in Rick.POSE_NAMES:
		var r = Rick.new()
		root.add_child(r)
		r.build(false)
		skel_ok = r.skel != null
		r.pose = "idle"
		for k in 150:
			r.step(1.0 / 60.0)
		r.pose = n
		for k in 150:
			r.step(1.0 / 60.0)
		var e := {"id": Rick.pose_id(n), "mouth_open": Rick.pose_mouth(n),
			"settled": {"mouth": _v(r.mouth_world()), "head": _v(r.head_world()), "hand": _v(r.hand_world()), "lap": _v(r.lap_world())}}
		var acc := {}
		for key in ["mouth", "head", "hand", "lap"]:
			acc[key] = {"sum": Vector3.ZERO, "lo": Vector3.INF, "hi": -Vector3.INF}
		for k in 240:
			r.step(1.0 / 60.0)
			var vals := {"mouth": r.mouth_world(), "head": r.head_world(), "hand": r.hand_world(), "lap": r.lap_world()}
			for key in vals:
				acc[key]["sum"] += vals[key]
				acc[key]["lo"] = (acc[key]["lo"] as Vector3).min(vals[key])
				acc[key]["hi"] = (acc[key]["hi"] as Vector3).max(vals[key])
		for key in acc:
			e[key] = {"mean": _v(acc[key]["sum"] / 240.0), "min": _v(acc[key]["lo"]), "max": _v(acc[key]["hi"])}
		out["poses"][n] = e
		r.queue_free()
	out["skeleton"] = skel_ok
	var f := FileAccess.open(OS.get_environment("OUT_JSON"), FileAccess.WRITE)
	f.store_string(JSON.stringify(out, "  ", false))
	f.close()
	print("RICK_POSES written, skeleton=", skel_ok)
	quit()
