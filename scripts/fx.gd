extends RefCounted
## Client-side one-shot effects. Purely visual, never networked state.

static func spawn(parent: Node, kind: String, pos: Vector3, size := 1.0) -> void:
	var mi := MeshInstance3D.new()
	var sm := SphereMesh.new()
	sm.radius = 0.5
	sm.height = 1.0
	mi.mesh = sm
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	var color := Color(1, 1, 1, 0.8)
	var grow := 2.0
	var life := 0.4
	match kind:
		"boom":
			color = Color(1.0, 0.55, 0.1, 0.9)
			grow = 7.0
			life = 0.55
		"poof":
			color = Color(0.95, 0.95, 0.95, 0.7)
			grow = 2.5
		"tape":
			color = Color(0.75, 0.75, 0.8, 0.9)
			grow = 1.2
			life = 0.3
		"splat":
			color = Color(1.0, 0.95, 0.85, 0.95)
			grow = 2.2
			life = 0.35
		"fire":
			color = Color(1.0, 0.4, 0.05, 0.8)
			grow = 3.0
			life = 0.5
		"steam":
			color = Color(0.85, 0.85, 0.9, 0.6)
			grow = 3.5
			life = 0.6
		"splash":
			color = Color(0.4, 0.7, 1.0, 0.8)
			grow = 3.0
	m.albedo_color = color
	mi.material_override = m
	parent.add_child(mi)
	mi.global_position = pos
	mi.scale = Vector3.ONE * 0.2 * size
	var tw := mi.create_tween()
	tw.set_parallel(true)
	tw.tween_property(mi, "scale", Vector3.ONE * grow * size, life).set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_CUBIC)
	tw.tween_property(m, "albedo_color:a", 0.0, life)
	tw.chain().tween_callback(mi.queue_free)
