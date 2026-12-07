extends "res://scripts/lobby/casino/table.gd"
## The PRIZE COUNTER: a wire cage with the casino-only wearables on a pegboard (scripts/cosmetics.gd,
## "currency": "chips"). A counter ledge runs along the outside of the wire (machine buttons,
## casino/buttons.gd; 2026-11-29, the owner: no floor spots, no screen text): under each prize its name and
## price, and one button: BUY (trade the chips for it and wear it), then WEAR / OFF once it's yours. An LED
## on the counter front shows your chips. Chips buy nothing else, ever: no Smuckbucks, no gifts. Bots can't.

const Cosmetics = preload("res://scripts/cosmetics.gd")
const Models = preload("res://scripts/models.gd")

var prizes: Array = []        # item ids, cheapest first
var st := {"bought": 0}
var led                       # every peer: the chips LED (a display-only keypad)
var _caps: Array = []         # client: each prize's button glyph (BUY / WEAR / OFF)


func _init() -> void:
	id = "cage"


## The ledge (along the wire, facing south) and a point on it: u toward the player, x across.
const TILT := 30.0
const LEDGE_Z := 1.42          # cage space: the ledge's middle, just outside the wire (at 1.2)


static func ledge_c(i: int) -> Vector3:
	return L.at(L.CAGE + Vector3(-1.8 + i * 0.9, 0.98, LEDGE_Z))


static func desk_n() -> Vector3:
	return Vector3(0, cos(deg_to_rad(TILT)), sin(deg_to_rad(TILT)))


static func desk_d() -> Vector3:
	return Vector3(0, -sin(deg_to_rad(TILT)), cos(deg_to_rad(TILT)))


## The prize models on the ledge (casino_area.gd loads them in the background while you're in the yard: a
## first load of each in build() was most of the Cage's 24 ms on the owner's PC).
static func model_names() -> Array:
	var out: Array = []
	for k in Cosmetics.ITEMS:
		if Cosmetics.currency(k) == "chips":
			var mdl := str(Cosmetics.ITEMS[k].get("model", k))
			out.append(mdl if "/" in mdl else "wear/" + mdl)
	return out


func build() -> void:
	for k in Cosmetics.ITEMS:
		if Cosmetics.currency(k) == "chips":
			prizes.append(k)
	prizes.sort_custom(func(a, b): return Cosmetics.price(a) < Cosmetics.price(b))
	var n := desk_n()
	var d := desk_d()
	var lb := Basis(Vector3(1, 0, 0), Vector3(0, 0, -1), Vector3(0, 1, 0))
	for i in prizes.size():
		var it: Dictionary = Cosmetics.ITEMS[prizes[i]]
		var e: Dictionary = btn.add(self, "p%d" % i, self, Buttons.face(ledge_c(i) + d * 0.05, n, -d), {"glyph": "BUY",
			"label": "BUY THE %s" % str(it.name).to_upper(), "color": Color(1.0, 0.8, 0.2), "size": Vector3(0.3, 0.05, 0.11), "glyph_h": 0.06})
		_caps.append(e.get("glyph"))
		if not Net.dedicated:
			var l := Label3D.new()
			l.text = "%s\n%s CHIPS" % [str(it.name).to_upper(), Chips.fmt(int(it.price))]
			l.font_size = 40
			l.pixel_size = 0.036 / 40.0
			l.modulate = Color(1, 0.95, 0.7)
			l.outline_size = 8
			l.outline_modulate = Color(0.1, 0.06, 0.02)
			l.double_sided = false
			l.transform = Buttons.face(ledge_c(i) - d * 0.1 + n * 0.003, n, -d) * Transform3D(lb, Vector3.ZERO)
			add_child(l)
			var mdl := str(it.get("model", prizes[i]))
			var mn := Models.place(self, mdl if "/" in mdl else "wear/" + mdl, spot(i) + Vector3(0, 1.45, -0.9), Vector3(0.45, 0, 0), 0.0)
			if mn != null and it.has("tint"):
				for mi in mn.find_children("*", "MeshInstance3D", true, false):
					var tm := StandardMaterial3D.new()
					tm.albedo_color = it.tint
					tm.metallic = 0.6
					tm.roughness = 0.3
					(mi as MeshInstance3D).material_override = tm
	# the ledge itself, a collider under it, the chips LED over the middle of the cage front
	var w := prizes.size() * 0.9 + 0.1
	var mid := L.at(L.CAGE + Vector3(-1.8 + (prizes.size() - 1) * 0.45, 0.98, LEDGE_Z))
	Build.collider(self, Vector3(w, 0.9, 0.3), Vector3(mid.x, L.C.y + 0.45, mid.z - 0.05))
	led = Keypad.new(btn, self, "led.", 0, 0, 0)
	led.build_led(self, Vector3(mid.x, L.C.y + 0.6, mid.z + 0.09), Vector3.UP, Vector3(0, 0, 1), 0.6, 0.22)   # (on the counter front)
	if led.lim != null:
		led.lim_text("YOUR CHIPS")
	if not Net.dedicated:
		var top := MeshInstance3D.new()
		var bm := BoxMesh.new()
		bm.size = Vector3(w, 0.05, 0.34)
		top.mesh = bm
		top.material_override = Build.mat(Color(0.28, 0.17, 0.1))
		top.transform = Buttons.face(mid - n * 0.025, n, -d)
		add_child(top)
		Build.box(self, Vector3(w - 0.04, 0.86, 0.26), Vector3(mid.x, L.C.y + 0.43, mid.z - 0.05), Color(0.55, 0.42, 0.28), Vector3.ZERO, false)


## Where you stand to buy prize i (in front of the counter, south side).
func spot(i: int) -> Vector3:
	return L.at(L.CAGE + Vector3(-1.8 + i * 0.9, 0, 1.95))


func prize_at(pos: Vector3) -> int:
	for i in prizes.size():
		var d := pos - spot(i)
		if absf(d.x) < 0.45 and absf(d.z) < 0.5 and d.y < 2.0:
			return i
	return -1


## Machine buttons: "p<i>" buys / wears / takes off prize i.
func on_button(pid: int, bid: String) -> void:
	var i := int(bid.substr(1))
	if i >= 0 and i < prizes.size():
		trade(pid, prizes[i])


## Server: buy (with chips) and wear, or wear / take off one you own. "" = done, else why not.
func trade(pid: int, item: String) -> String:
	if not Net._wallets.has(pid) or Net.is_bot(pid):
		return "wallet"
	var w: Dictionary = Net._wallets[pid].w
	var slot := Cosmetics.slot_of(item)
	if w.owned.has(item):
		var off := str(w.outfit.get(slot, "")) == item
		Net.shop_do(pid, "wear", "" if off else item, slot)
		led.flash(pid, "TAKEN OFF" if off else "WEARING IT", Color(0.6, 0.85, 1.0), 2.0)
		return ""
	var price := Cosmetics.price(item)
	if casino.chips_of(pid) < price:
		led.flash(pid, "%s MORE CHIPS" % Chips.fmt(price - casino.chips_of(pid)))
		return "chips"
	if not casino.spend(pid, price):
		return "chips"
	w.owned.append(item)
	st.bought += 1
	Net.shop_do(pid, "wear", item, slot)   # saves, re-dresses you, sends the wallet
	led.flash(pid, "PRIZE!\nIT'S YOURS", Color(0.5, 1.0, 0.45), 4.0)
	sfx("cash", spot(0) + Vector3(0, 1.5, 0), 1.2, 1.2)
	callout("%s traded %s chips for the %s" % [mode.pname_of(pid), Chips.fmt(price), Cosmetics.ITEMS[item].name])
	return ""


# ------------------------------------------------------------------ client

## BUY until it's mine, then WEAR / OFF (from my own wallet copy).
func _state_of(i: int) -> String:
	var item: String = prizes[i]
	var wl: Dictionary = Net.my_wallet
	if not wl.get("owned", []).has(item):
		return "buy"
	return "off" if str(wl.get("outfit", {}).get(Cosmetics.slot_of(item), "")) == item else "wear"


func _process(_dt: float) -> void:
	if Net.dedicated or led == null:
		return
	for i in mini(prizes.size(), _caps.size()):
		var g = _caps[i]
		if g != null and is_instance_valid(g):
			(g as Label3D).text = {"buy": "BUY", "wear": "WEAR", "off": "OFF"}[_state_of(i)]
	var c := maxi(0, int(casino.me.get("chips", 0)))
	led.status = Chips.fmt(c)
	led.status_col = Color(1, 0.85, 0.3)
	led.redraw(0)


func button_label(bid: String) -> String:
	var i := int(bid.substr(1))
	if i < 0 or i >= prizes.size():
		return ""
	var it: Dictionary = Cosmetics.ITEMS[prizes[i]]
	match _state_of(i):
		"wear":
			return "WEAR THE %s" % it.name
		"off":
			return "TAKE OFF THE %s" % it.name
	return "BUY THE %s (%s CHIPS)" % [it.name, Chips.fmt(int(it.price))]


## Client: BUY is lit only when I have the chips.
func button_lit(bid: String) -> bool:
	var i := int(bid.substr(1))
	if i < 0 or i >= prizes.size():
		return false
	return _state_of(i) != "buy" or int(casino.me.get("chips", 0)) >= Cosmetics.price(prizes[i])


## The camera: after your first press at the counter it's at your eyes over the prize you pressed (the prizes on
## the pegboard behind the wire, the LED over them). Walking away gives the orbit camera back.
func focus_xf(_p):
	if not btn.engaged(id):
		return null
	var i := clampi(int(str(btn.last_press.bid).substr(1)), 0, prizes.size() - 1)
	var c := ledge_c(i)
	return {"xf": Transform3D(Basis(), c + Vector3(0, 0.95, 1.6)).looking_at(c + Vector3(0, 0.55, -0.9), Vector3.UP), "key": i}


## (No card, no prompt line: the counter, its buttons and the LED say it all.)
func panel(_p) -> Dictionary:
	return {}


func prompt(_p) -> String:
	return ""
