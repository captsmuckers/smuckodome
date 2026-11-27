extends AnimatableBody3D
## Moving obstacles the server animates: elevator floors, cars, sprinkler arms.
## Bit 0 of net_flags tints it (e.g. greased floor).

const Build = preload("res://scripts/build.gd")

var game
var eid := 0
var puppet := false
var net_sync := true
var net_flags := 0

var _meshes: Array = []
var _base: Array = []
var _shown := 0
var _tgt_pos := Vector3.ZERO
var _tgt_rot := Quaternion.IDENTITY


func setup(d: Dictionary) -> void:
	_meshes = Build.add_parts(self, d.get("parts", []), not Net.dedicated)
	var pm := PhysicsMaterial.new()
	pm.friction = float(d.get("friction", 0.8))
	physics_material_override = pm
	for mi in _meshes:
		var mt: StandardMaterial3D = mi.material_override.duplicate()
		mi.material_override = mt
		_base.append(mt.albedo_color)


func make_puppet() -> void:
	sync_to_physics = false
	collision_layer = 0
	collision_mask = 0
	_tgt_pos = global_position
	_tgt_rot = global_basis.get_rotation_quaternion()


func net_apply(p: Vector3, q: Quaternion, fl: int) -> void:
	_tgt_pos = p
	_tgt_rot = q
	net_flags = fl


func set_slippery(on: bool) -> void:
	set_meta("slippery", on)
	physics_material_override.friction = 0.03 if on else 0.8
	net_flags = 1 if on else 0
	_tint()


func _physics_process(dt: float) -> void:
	if puppet:
		var a := 1.0 - exp(-20.0 * dt)
		global_position = global_position.lerp(_tgt_pos, a)
		global_basis = Basis(global_basis.get_rotation_quaternion().slerp(_tgt_rot, a))
		_tint()


func _tint() -> void:
	if net_flags == _shown:
		return
	_shown = net_flags
	for i in _meshes.size():
		_meshes[i].material_override.albedo_color = _base[i].lerp(Color(1.0, 0.85, 0.2), 0.65) if net_flags & 1 else _base[i]
