extends RefCounted
## Wearables you buy with Smuckbucks in the mirror booth: hats, face stuff, backpacks.
## Models: models/wear/<id>.glb (Kenney CC0, base of each model at its origin).
## An outfit is {"head": id, "face": id, "back": id} (missing / "" = nothing in that slot).
## Wallets live on the server: see scripts/wallet.gd.

const Models = preload("res://scripts/models.gd")

const SLOTS := ["head", "face", "back"]
const SLOT_NAMES := {"head": "Hats", "face": "Face", "back": "Back"}

## id -> name, slot, price, w (width in metres), at (offset from the head / torso bone, metres:
## x right, y up, z towards the back), yaw (degrees), tilt (degrees, nose up).
const ITEMS := {
	# --- hats -----------------------------------------------------------------------------
	"ballcap": {"name": "Ball Cap", "slot": "head", "price": 60, "w": 0.85, "at": Vector3(0, 0.78, 0), "yaw": 180.0},
	"hardhat": {"name": "Hard Hat", "slot": "head", "price": 80, "w": 0.9, "at": Vector3(0, 0.74, 0), "yaw": 180.0},
	"beret": {"name": "Beret", "slot": "head", "price": 90, "w": 0.95, "at": Vector3(0, 0.8, 0), "yaw": 90.0},
	"farmercap": {"name": "Farmer Cap", "slot": "head", "price": 100, "w": 0.9, "at": Vector3(0, 0.72, 0), "yaw": 90.0},
	"bigcap": {"name": "Trucker Cap", "slot": "head", "price": 120, "w": 0.92, "at": Vector3(0, 0.68, 0), "yaw": 180.0},
	"strawhat": {"name": "Straw Hat", "slot": "head", "price": 150, "w": 1.4, "at": Vector3(0, 0.74, 0)},
	"wizardcap": {"name": "Feather Cap", "slot": "head", "price": 180, "w": 0.95, "at": Vector3(0, 0.74, 0), "yaw": 90.0},
	"pot": {"name": "Cooking Pot", "slot": "head", "price": 120, "w": 0.8, "at": Vector3(0, 0.66, 0)},
	"cone": {"name": "Traffic Cone", "slot": "head", "price": 150, "w": 0.6, "at": Vector3(0, 0.8, 0)},
	"pancakes": {"name": "Pancake Stack", "slot": "head", "price": 140, "w": 0.85, "at": Vector3(0, 0.82, 0)},
	"donut": {"name": "Donut Halo", "slot": "head", "price": 160, "w": 0.55, "at": Vector3(0, 1.02, 0)},
	"armyhelmet": {"name": "Army Helmet", "slot": "head", "price": 200, "w": 1.0, "at": Vector3(0, 0.3, 0), "yaw": 90.0},
	"racinghelmet": {"name": "Racing Helmet", "slot": "head", "price": 300, "w": 1.0, "at": Vector3(0, -0.05, 0), "yaw": 90.0},
	"astrohelmet": {"name": "Space Helmet", "slot": "head", "price": 400, "w": 1.05, "at": Vector3(0, -0.05, 0), "yaw": 90.0},
	"pumpkinhead": {"name": "Pumpkin Head", "slot": "head", "price": 350, "w": 1.2, "at": Vector3(0, -0.12, 0)},
	"bobcut": {"name": "Bob Cut", "slot": "head", "price": 120, "w": 0.95, "at": Vector3(0, -0.15, 0.02), "yaw": 90.0},
	"pigtails": {"name": "Pigtails", "slot": "head", "price": 120, "w": 1.2, "at": Vector3(0, 0.3, 0.1), "yaw": 180.0},
	"ponytail": {"name": "Ponytail", "slot": "head", "price": 120, "w": 0.3, "at": Vector3(0, 0.4, 0.45), "yaw": 90.0},
	"ears_a": {"name": "Cat Ears", "slot": "head", "price": 200, "w": 0.9, "at": Vector3(0, 0.72, 0)},
	"ears_b": {"name": "Floppy Ears", "slot": "head", "price": 200, "w": 1.5, "at": Vector3(0, 0.6, 0)},
	"ears_c": {"name": "Bear Ears", "slot": "head", "price": 200, "w": 0.9, "at": Vector3(0, 0.72, 0)},
	"ears_d": {"name": "Bunny Ears", "slot": "head", "price": 250, "w": 1.5, "at": Vector3(0, 0.7, 0)},
	# --- face -----------------------------------------------------------------------------
	"glasses": {"name": "Glasses", "slot": "face", "price": 50, "w": 0.7, "at": Vector3(0, 0.28, -0.45), "yaw": 270.0},
	"sunglasses": {"name": "Sunglasses", "slot": "face", "price": 90, "w": 0.7, "at": Vector3(0, 0.28, -0.45), "yaw": 270.0},
	"roundglasses": {"name": "Round Specs", "slot": "face", "price": 80, "w": 0.75, "at": Vector3(0, 0.35, -0.43)},
	"retroglasses": {"name": "Retro Specs", "slot": "face", "price": 100, "w": 0.75, "at": Vector3(0, 0.35, -0.43)},
	"facemask": {"name": "Oxygen Mask", "slot": "face", "price": 60, "w": 0.6, "at": Vector3(0, -0.02, -0.45), "yaw": 90.0},
	"beard": {"name": "Big Beard", "slot": "face", "price": 200, "w": 0.8, "at": Vector3(0, -0.05, -0.25)},
	"snout": {"name": "Animal Snout", "slot": "face", "price": 180, "w": 0.4, "at": Vector3(0, 0.2, -0.45), "yaw": 90.0},
	# --- back -----------------------------------------------------------------------------
	"backpack": {"name": "Backpack", "slot": "back", "price": 100, "w": 0.6, "at": Vector3(0, 0.0, 0.26), "yaw": 180.0},
	"armypack": {"name": "Army Pack", "slot": "back", "price": 150, "w": 0.6, "at": Vector3(0, 0.0, 0.26), "yaw": 180.0},
	"adventurepack": {"name": "Adventure Pack", "slot": "back", "price": 200, "w": 0.6, "at": Vector3(0, 0.0, 0.26), "yaw": 180.0},
	"jetpack": {"name": "Jetpack", "slot": "back", "price": 500, "w": 0.6, "at": Vector3(0, 0.0, 0.26), "yaw": 180.0},
	"shield": {"name": "Shield", "slot": "back", "price": 250, "w": 0.6, "at": Vector3(0, -0.15, 0.3), "yaw": 180.0},
	"tail_a": {"name": "Fox Tail", "slot": "back", "price": 200, "w": 0.2, "at": Vector3(0, -0.4, 0.25), "yaw": 180.0},
	"tail_b": {"name": "Bunny Tail", "slot": "back", "price": 150, "w": 0.25, "at": Vector3(0, -0.35, 0.25), "yaw": 180.0},
}


## Fitting-room tests (lobby --lab=fitting --fit-yaws=...): extra yaw for the next dress() calls.
static var test_yaw := 0.0


static func valid(id: String) -> bool:
	return ITEMS.has(id)


static func slot_of(id: String) -> String:
	return str(ITEMS[id].slot) if ITEMS.has(id) else ""


static func price(id: String) -> int:
	return int(ITEMS[id].price) if ITEMS.has(id) else 0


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
		var bone := skel.find_bone("torso" if slot == "back" else "head")
		if bone < 0:
			continue
		var att := BoneAttachment3D.new()
		att.name = "wear_att_" + slot
		att.bone_name = skel.get_bone_name(bone)
		skel.add_child(att)
		# An upright, unscaled frame that follows the bone's position (not its rotation, which
		# differs from the rest pose in the animations), so items are sized and placed in metres.
		var anchor := WearAnchor.new()
		anchor.name = "wear_" + slot
		anchor.att = att
		anchor.body = holder
		att.add_child(anchor)
		var at: Vector3 = it.get("at", Vector3.ZERO)
		var yaw := float(it.get("yaw", 0.0)) + test_yaw   # test_yaw: fitting-room screenshots only
		var m := Models.place(anchor, "wear/" + id, Vector3(at.x, at.y, -at.z), Vector3(float(it.w), 0, 0), yaw)
		if m != null:
			m.rotation_degrees.x = float(it.get("tilt", 0.0))


class WearAnchor extends Node3D:
	## Follows the bone's position AND its rotation, measured relative to the first pose we see
	## (the idle pose), so a hat sits upright in idle and tilts with the head when it nods,
	## leans into a run, sits in a cart or falls over. (The skeleton's rest pose can't be the
	## reference: in these models it's rotated far away from how the animations hold the head.)
	var att: Node3D
	var body: Node3D
	var _corr = null       # Basis: bone basis -> upright frame, captured from the idle pose
	var _frames := 0

	func _ready() -> void:
		top_level = true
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
			global_transform = Transform3D(body.global_basis.orthonormalized(), att.global_position)
			return
		global_transform = Transform3D(bb * _corr, att.global_position)
