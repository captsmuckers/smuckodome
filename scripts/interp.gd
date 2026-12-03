extends RefCounted
## Physics interpolation helpers (opt-in: main.gd turns it off from the root, game.gd `_make` turns it on
## for the networked bodies). A body's global_transform is its newest physics tick; the picture shows it
## up to one tick (1/60 s) behind that, between its last two ticks. Code that runs every frame (_process)
## and places something by a body must use where it's DRAWN, or it trails/jitters on 120 Hz screens.
##   Interp.drawn(body)                      the body's transform as drawn this frame
##   Interp.to_drawn(body) * xf              move a transform measured off the body's tick (its bones,
##                                           global_position...) to where the body is drawn
##   Interp.off(node)                        a node moved at render rate: never interpolate it. A child of
##                                           a body that is OFF follows the drawn body by itself.


static func drawn(n: Node3D) -> Transform3D:
	return n.get_global_transform_interpolated() if n.is_physics_interpolated_and_enabled() else n.global_transform


static func drawn_pos(n: Node3D) -> Vector3:
	return drawn(n).origin


static func to_drawn(n: Node3D) -> Transform3D:
	if not n.is_physics_interpolated_and_enabled():
		return Transform3D.IDENTITY
	return n.get_global_transform_interpolated() * n.global_transform.affine_inverse()


static func off(n: Node) -> void:
	n.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF
