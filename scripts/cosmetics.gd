extends RefCounted
## Wearables you buy with Smuckbucks in the mirror booth: hats, face stuff, backpacks.
## Models: models/wear/<id>.glb (Kenney CC0, base of each model at its origin).
## An outfit is {"head": id, "face": id, "back": id} (missing / "" = nothing in that slot).
## Wallets live on the server: see scripts/wallet.gd.

const Interp = preload("res://scripts/interp.gd")
const Models = preload("res://scripts/models.gd")

const SLOTS := ["head", "face", "back"]
const SLOT_NAMES := {"head": "Hats", "face": "Face", "back": "Back"}

## id -> name, slot, price, w (width in metres), at (offset from the head / torso bone, metres:
## x right, y up, z towards the back), yaw (degrees), tilt (degrees, nose up).
const ITEMS := {
	# --- hats -----------------------------------------------------------------------------
	"ballcap": {"name": "Ball Cap", "slot": "head", "price": 60, "w": 0.5, "at": Vector3(0, 0.27, 0), "yaw": 90.0},
	"hardhat": {"name": "Hard Hat", "slot": "head", "price": 80, "w": 0.52, "at": Vector3(0, 0.26, 0), "yaw": 90.0},
	"beret": {"name": "Beret", "slot": "head", "price": 90, "w": 0.512, "at": Vector3(0, 0.33, 0)},
	"farmercap": {"name": "Farmer Cap", "slot": "head", "price": 100, "w": 0.477, "at": Vector3(0, 0.3, 0)},
	"bigcap": {"name": "Trucker Cap", "slot": "head", "price": 120, "w": 0.449, "at": Vector3(0, 0.26, 0)},
	"strawhat": {"name": "Straw Hat", "slot": "head", "price": 150, "w": 0.794, "at": Vector3(0, 0.3, 0)},
	"wizardcap": {"name": "Feather Cap", "slot": "head", "price": 180, "w": 0.578, "at": Vector3(0, 0.3, 0)},
	"pot": {"name": "Cooking Pot", "slot": "head", "price": 120, "w": 0.42, "at": Vector3(0, 0.33, 0)},
	"cone": {"name": "Traffic Cone", "slot": "head", "price": 150, "w": 0.32, "at": Vector3(0, 0.4, 0)},
	"pancakes": {"name": "Pancake Stack", "slot": "head", "price": 140, "w": 0.45, "at": Vector3(0, 0.47, 0)},
	"donut": {"name": "Donut Halo", "slot": "head", "price": 160, "w": 0.29, "at": Vector3(0, 0.62, 0)},
	"armyhelmet": {"name": "Army Helmet", "slot": "head", "price": 200, "w": 0.542, "at": Vector3(0, 0.14, 0)},
	"racinghelmet": {"name": "Racing Helmet", "slot": "head", "price": 300, "w": 0.523, "at": Vector3(0, -0.08, 0)},
	"astrohelmet": {"name": "Space Helmet", "slot": "head", "price": 400, "w": 0.569, "at": Vector3(0, -0.1, 0)},
	"pumpkinhead": {"name": "Pumpkin Head", "slot": "head", "price": 350, "w": 0.8, "at": Vector3(0, -0.12, 0)},
	"bobcut": {"name": "Bob Cut", "slot": "head", "price": 120, "w": 0.461, "at": Vector3(0, -0.07, 0.02)},
	"pigtails": {"name": "Pigtails", "slot": "head", "price": 120, "w": 0.617, "at": Vector3(0, 0.1, 0.1)},
	"ponytail": {"name": "Ponytail", "slot": "head", "price": 120, "w": 0.148, "at": Vector3(0, 0.05, 0.28)},
	"ears_a": {"name": "Cat Ears", "slot": "head", "price": 200, "w": 0.471, "at": Vector3(0, 0.36, 0)},
	"ears_b": {"name": "Floppy Ears", "slot": "head", "price": 200, "w": 0.95, "at": Vector3(0, 0.25, 0)},
	"ears_c": {"name": "Bear Ears", "slot": "head", "price": 200, "w": 0.513, "at": Vector3(0, 0.36, 0)},
	"ears_d": {"name": "Bunny Ears", "slot": "head", "price": 250, "w": 0.947, "at": Vector3(0, 0.36, 0)},
	# --- face -----------------------------------------------------------------------------
	"glasses": {"name": "Glasses", "slot": "face", "price": 50, "w": 0.37, "at": Vector3(0, 0.17, -0.14)},
	"sunglasses": {"name": "Sunglasses", "slot": "face", "price": 90, "w": 0.37, "at": Vector3(0, 0.17, -0.14)},
	"roundglasses": {"name": "Round Specs", "slot": "face", "price": 80, "w": 0.379, "at": Vector3(0, 0.14, -0.13)},
	"retroglasses": {"name": "Retro Specs", "slot": "face", "price": 100, "w": 0.379, "at": Vector3(0, 0.14, -0.13)},
	"facemask": {"name": "Oxygen Mask", "slot": "face", "price": 60, "w": 0.36, "at": Vector3(0, 0.03, -0.16)},
	"beard": {"name": "Big Beard", "slot": "face", "price": 200, "w": 0.401, "at": Vector3(0, -0.1, -0.1)},
	"snout": {"name": "Animal Snout", "slot": "face", "price": 180, "w": 0.236, "at": Vector3(0, 0.02, -0.2)},
	# --- back -----------------------------------------------------------------------------
	"backpack": {"name": "Backpack", "slot": "back", "price": 100, "w": 0.433, "at": Vector3(0, -0.03, 0.13)},
	"armypack": {"name": "Army Pack", "slot": "back", "price": 150, "w": 0.421, "at": Vector3(0, -0.03, 0.13)},
	"adventurepack": {"name": "Adventure Pack", "slot": "back", "price": 200, "w": 0.433, "at": Vector3(0, -0.03, 0.13)},
	"jetpack": {"name": "Jetpack", "slot": "back", "price": 500, "w": 0.444, "at": Vector3(0, -0.03, 0.13)},
	"shield": {"name": "Shield", "slot": "back", "price": 250, "w": 0.525, "at": Vector3(0, -0.2, 0.14)},
	"tail_a": {"name": "Fox Tail", "slot": "back", "price": 200, "w": 0.148, "at": Vector3(0, -0.3, 0.14)},
	"tail_b": {"name": "Bunny Tail", "slot": "back", "price": 150, "w": 0.169, "at": Vector3(0, -0.27, 0.12)},
	# --- casino prize counter (docs/designs/casino.md): priced in casino chips, never sold for Smuckbucks.
	# "model" reuses another wearable's model (or any models/ path), "tint" recolours it.
	"dealer_visor": {"name": "Dealer Visor", "slot": "head", "price": 5000, "currency": "chips", "model": "ballcap", "tint": Color(0.15, 0.6, 0.3), "w": 0.5, "at": Vector3(0, 0.27, 0), "yaw": 90.0},
	"highroller_shades": {"name": "High Roller Shades", "slot": "face", "price": 10000, "currency": "chips", "model": "sunglasses", "tint": Color(1.0, 0.8, 0.25), "w": 0.37, "at": Vector3(0, 0.17, -0.14)},
	"gold_jetpack": {"name": "Gold Jetpack", "slot": "back", "price": 25000, "currency": "chips", "model": "jetpack", "tint": Color(1.0, 0.8, 0.25), "w": 0.444, "at": Vector3(0, -0.03, 0.13)},
	"sequin_helmet": {"name": "Sequin Helmet", "slot": "head", "price": 50000, "currency": "chips", "model": "astrohelmet", "tint": Color(1.0, 0.45, 0.85), "w": 0.569, "at": Vector3(0, -0.1, 0)},
	"golden_toilet": {"name": "Golden Toilet Hat", "slot": "head", "price": 250000, "currency": "chips", "model": "furniture/toilet", "tint": Color(1.0, 0.82, 0.3), "w": 0.42, "at": Vector3(0, 0.36, 0)},
}


## Bones the items ride on (Kenney Animated Characters rig; lowercase = the old Mini Characters rig).
const HEAD_BONES := ["Head", "head"]
const BACK_BONES := ["Chest", "torso"]


## Fitting-room tests (lobby --lab=fitting --fit-yaws=...): extra yaw for the next dress() calls.
static var test_yaw := 0.0


static func valid(id: String) -> bool:
	return ITEMS.has(id)


static func slot_of(id: String) -> String:
	return str(ITEMS[id].slot) if ITEMS.has(id) else ""


static func price(id: String) -> int:
	return int(ITEMS[id].price) if ITEMS.has(id) else 0


## "coins" (the mirror shop) or "chips" (the casino prize counter only).
static func currency(id: String) -> String:
	return str(ITEMS[id].get("currency", "coins")) if ITEMS.has(id) else "coins"


## Items of one slot, cheapest first.
static func in_slot(slot: String) -> Array:
	var out: Array = []
	for id in ITEMS:
		if ITEMS[id].slot == slot:
			out.append(id)
	out.sort_custom(func(a, b): return ITEMS[a].price < ITEMS[b].price or (ITEMS[a].price == ITEMS[b].price and a < b))
	return out


## Drops anything that isn't a real item in the right slot.
static func clean(outfit) -> Dictionary:
	var out := {}
	if outfit is Dictionary:
		for slot in SLOTS:
			var id := str(outfit.get(slot, ""))
			if ITEMS.has(id) and ITEMS[id].slot == slot:
				out[slot] = id
	return out


## Takes every wearable off a placed character.
static func undress(holder: Node3D) -> void:
	if holder == null:
		return
	for n in holder.find_children("wear_att_*", "BoneAttachment3D", true, false):
		n.get_parent().remove_child(n)
		n.queue_free()


## Puts an outfit on a placed character (the holder Models.place returned). Hats and face things
## ride on the head bone, back things on the torso, so they move with every animation.
static func dress(holder: Node3D, outfit: Dictionary) -> void:
	if holder == null or outfit.is_empty():
		return
	var sk := holder.find_children("*", "Skeleton3D", true, false)
	if sk.is_empty():
		return
	var skel: Skeleton3D = sk[0]
	for slot in SLOTS:
		var id := str(outfit.get(slot, ""))
		if not ITEMS.has(id):
			continue
		var it: Dictionary = ITEMS[id]
		var anchor := _mount(holder, skel, slot, "wear_att_" + slot, "wear_" + slot)
		if anchor == null:
			continue
		var at: Vector3 = it.get("at", Vector3.ZERO)
		var yaw := float(it.get("yaw", 0.0)) + test_yaw   # test_yaw: fitting-room screenshots only
		var mdl := str(it.get("model", id))
		var m := Models.place(anchor, mdl if "/" in mdl else "wear/" + mdl, Vector3(at.x, at.y, -at.z), Vector3(float(it.w), 0, 0), yaw)
		if m != null:
			m.rotation_degrees.x = float(it.get("tilt", 0.0))
			if it.has("tint"):   # prize-counter recolours: a shiny tinted copy of each material
				for mi in m.find_children("*", "MeshInstance3D", true, false):
					var tm := StandardMaterial3D.new()
					tm.albedo_color = it.tint
					tm.metallic = 0.6
					tm.roughness = 0.3
					(mi as MeshInstance3D).material_override = tm


## An upright frame riding on the head (or, for "back", the torso) bone, in metres; for things that
## aren't shop items (the lobby's earned champion crown and dunce cap). Named so undress() keeps it.
## Returns null if the character has no skeleton.
static func mount(holder: Node3D, slot: String, att_name: String) -> Node3D:
	if holder == null:
		return null
	var sk := holder.find_children("*", "Skeleton3D", true, false)
	if sk.is_empty():
		return null
	return _mount(holder, sk[0], slot, att_name, att_name + "_frame")


static func _mount(holder: Node3D, skel: Skeleton3D, slot: String, att_name: String, anchor_name: String) -> Node3D:
	var bone := -1
	for bn in (BACK_BONES if slot == "back" else HEAD_BONES):
		bone = skel.find_bone(bn)
		if bone >= 0:
			break
	if bone < 0:
		return null
	var att := BoneAttachment3D.new()
	att.name = att_name
	att.bone_name = skel.get_bone_name(bone)
	skel.add_child(att)
	# An upright, unscaled frame that follows the bone's position (not its rotation, which
	# differs from the rest pose in the animations), so items are sized and placed in metres.
	var anchor := WearAnchor.new()
	anchor.name = anchor_name
	anchor.att = att
	anchor.body = holder
	if skel.get_bone_name(bone) != skel.get_bone_name(bone).to_lower():
		# Animated Characters rig: its rest pose stands straight, so the hat can follow the head
		# exactly (the idle turns the head a bit; the item turns with it).
		var rel := Transform3D.IDENTITY
		var n: Node = skel
		while n != holder and n is Node3D:
			rel = (n as Node3D).transform * rel
			n = n.get_parent()
		anchor.corr_init = (rel.basis * skel.get_bone_global_rest(bone).basis).orthonormalized().inverse()
	att.add_child(anchor)
	return anchor


class WearAnchor extends Node3D:
	## Follows the bone's position AND its rotation, measured relative to the first pose we see
	## (the idle pose), so a hat sits upright in idle and tilts with the head when it nods,
	## leans into a run, sits in a cart or falls over. (The old Mini Characters' rest pose couldn't be
	## the reference: it's rotated far away from how their animations hold the head. The Animated
	## Characters rig rests straight, so dress() hands us corr_init from the rest pose instead.)
	var att: Node3D
	var body: Node3D
	var corr_init = null   # Basis from the rest pose (set by dress() when the rig allows it)
	var _corr = null       # Basis: bone basis -> upright frame, captured from the idle pose
	var _frames := 0

	func _ready() -> void:
		top_level = true
		Interp.off(self)   # moved every frame; placed where the body is drawn (Interp.to_drawn)
		if corr_init != null:
			_corr = corr_init
		_follow()

	func _process(_dt: float) -> void:
		_follow()

	func _follow() -> void:
		if not (is_instance_valid(att) and is_instance_valid(body) and body.is_inside_tree()):
			return
		var bb: Basis = att.global_basis.orthonormalized()
		if _corr == null:
			_frames += 1
			# wait a couple of frames so the animation has posed the skeleton
			if _frames >= 3:
				_corr = bb.inverse() * body.global_basis.orthonormalized()
			global_transform = Interp.to_drawn(body) * Transform3D(body.global_basis.orthonormalized(), att.global_position)
			return
		global_transform = Interp.to_drawn(body) * Transform3D(bb * _corr, att.global_position)
