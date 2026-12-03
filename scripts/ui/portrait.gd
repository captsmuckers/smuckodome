extends RefCounted
## Character portraits for UI cards (the results card): the player's real look, outfit and team tint, in its
## own little 3D world rendered into a SubViewport. `live` keeps it animating (the podium); otherwise it is
## drawn once in a pose and stays a still picture. Returns null on a headless / dedicated peer (nothing draws).

const Models = preload("res://scripts/models.gd")
const Cosmetics = preload("res://scripts/cosmetics.gd")
const Teams = preload("res://scripts/teams.gd")
const Looks = preload("res://scripts/looks.gd")


## parent: any node in the tree (the viewport lives there). shot: "head" (head and shoulders) or "body"
## (waist up, for the podium). anim: the character animation to play / pose ("idle", "emote-yes"...).
static func make(parent: Node, look: String, outfit: Dictionary, tint, px: Vector2i, shot := "head", anim := "idle", live := false) -> Texture2D:
	if DisplayServer.get_name() == "headless" or Net.dedicated:
		return null
	var vp := SubViewport.new()
	vp.size = px
	vp.transparent_bg = true
	vp.own_world_3d = true
	vp.msaa_3d = Viewport.MSAA_4X
	vp.render_target_update_mode = SubViewport.UPDATE_ALWAYS if live else SubViewport.UPDATE_ONCE
	parent.add_child(vp)
	var env := WorldEnvironment.new()
	var en := Environment.new()
	en.background_mode = Environment.BG_CLEAR_COLOR
	en.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	en.ambient_light_color = Color(1, 0.97, 0.92)
	en.ambient_light_energy = 0.8
	env.environment = en
	vp.add_child(env)
	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-38, 28, 0)
	sun.light_energy = 1.3
	vp.add_child(sun)
	var holder := Models.place(vp, "characters/" + (look if Looks.valid(look) else Looks.LIST[0][0]), Vector3.ZERO, Vector3(0, 1.7, 0), 0.0)
	if holder != null:
		holder.scale = Looks.build_of(look)
		Cosmetics.dress(holder, Cosmetics.clean(outfit))
		if tint is Color:
			Teams.dress(holder, tint)
		var aps := holder.find_children("*", "AnimationPlayer", true, false)
		if not aps.is_empty():
			var ap: AnimationPlayer = aps[0]
			var a := anim if ap.has_animation(anim) else "idle"
			if ap.has_animation(a):
				ap.get_animation(a).loop_mode = Animation.LOOP_LINEAR
				ap.play(a)
				ap.seek(0.35, true)   # (a still picture: a pose, not the bind pose)
	var cam := Camera3D.new()
	cam.fov = 30.0
	vp.add_child(cam)
	var at := Vector3(0, 1.28, 0) if shot == "head" else Vector3(0, 1.0, 0)
	var dist := 1.85 if shot == "head" else 3.1
	cam.position = at + Vector3(0.18, 0.12, 1.0).normalized() * dist
	cam.look_at(at, Vector3.UP)
	return vp.get_texture()
