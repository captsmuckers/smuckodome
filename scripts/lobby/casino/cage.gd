extends "res://scripts/lobby/casino/table.gd"
## The PRIZE COUNTER: a wire cage with the casino-only wearables on a pegboard (scripts/cosmetics.gd,
## "currency": "chips"). Stand in front of a prize and press {use}: trade the chips for it and wear it.
## Already yours: {use} wears it / takes it off. Chips buy nothing else, ever: no Smuckbucks, no gifts.

const Cosmetics = preload("res://scripts/cosmetics.gd")
const Models = preload("res://scripts/models.gd")

var prizes: Array = []        # item ids, cheapest first
var st := {"bought": 0}


func _init() -> void:
	id = "cage"


func build() -> void:
	for k in Cosmetics.ITEMS:
		if Cosmetics.currency(k) == "chips":
			prizes.append(k)
	prizes.sort_custom(func(a, b): return Cosmetics.price(a) < Cosmetics.price(b))
	for i in prizes.size():
		var it: Dictionary = Cosmetics.ITEMS[prizes[i]]
		var at := spot(i)
		var l := Build.label(self, "%s\n%s chips" % [it.name, Chips.fmt(int(it.price))], at + Vector3(0, 1.0, -0.15), 22, Color(1, 0.95, 0.7), false)
		l.pixel_size = 0.005
		l.outline_size = 6
		if not Net.dedicated:
			var mdl := str(it.get("model", prizes[i]))
			var n := Models.place(self, mdl if "/" in mdl else "wear/" + mdl, at + Vector3(0, 1.45, -0.9), Vector3(0.45, 0, 0), 0.0)
			if n != null and it.has("tint"):
				for mi in n.find_children("*", "MeshInstance3D", true, false):
					var tm := StandardMaterial3D.new()
					tm.albedo_color = it.tint
					tm.metallic = 0.6
					tm.roughness = 0.3
					(mi as MeshInstance3D).material_override = tm
	key_hint("{use} at a prize: trade chips for it", L.at(L.CAGE + Vector3(0, 2.2, 1.9)), 6.0)


## Where you stand to buy prize i (in front of the cage, south side).
func spot(i: int) -> Vector3:
	return L.at(L.CAGE + Vector3(-1.8 + i * 0.9, 0, 1.75))


func prize_at(pos: Vector3) -> int:
	for i in prizes.size():
		var d := pos - spot(i)
		if absf(d.x) < 0.45 and absf(d.z) < 0.8 and d.y < 2.0:
			return i
	return -1


func tick(_dt: float) -> void:
	for p in inside_players():
		if not (pressed(p.peer_id) & 8) or p.grab_target != null or not casino.seat_of(p).is_empty():
			continue
		var i := prize_at(p.global_position)
		if i >= 0:
			trade(p.peer_id, prizes[i])


## Server: buy (with chips) and wear, or wear / take off one you own. "" = done, else why not.
func trade(pid: int, item: String) -> String:
	if not Net._wallets.has(pid) or Net.is_bot(pid):
		return "wallet"
	var w: Dictionary = Net._wallets[pid].w
	var slot := Cosmetics.slot_of(item)
	if w.owned.has(item):
		Net.shop_do(pid, "wear", "" if str(w.outfit.get(slot, "")) == item else item, slot)
		return ""
	var price := Cosmetics.price(item)
	if casino.chips_of(pid) < price:
		note(pid, "The %s costs %s chips (you have %s)" % [Cosmetics.ITEMS[item].name, Chips.fmt(price), Chips.fmt(casino.chips_of(pid))], false)
		return "chips"
	if not casino.spend(pid, price):
		return "chips"
	w.owned.append(item)
	st.bought += 1
	Net.shop_do(pid, "wear", item, slot)   # saves, re-dresses you, sends the wallet
	note(pid, "PRIZE! The %s is yours." % Cosmetics.ITEMS[item].name, true)
	sfx("cash", spot(0) + Vector3(0, 1.5, 0), 1.2, 1.2)
	callout("%s traded %s chips for the %s" % [mode.pname_of(pid), Chips.fmt(price), Cosmetics.ITEMS[item].name])
	return ""


func panel(p) -> Dictionary:
	var k := prompt(p)
	if k == "":
		return {}
	return {"title": "PRIZE COUNTER", "how": "Trade chips for casino-only wearables (they're yours to keep).", "bet": "", "keys": k}


func prompt(p) -> String:
	if held_by(p) != null:
		return ""
	var i := prize_at(p.global_position)
	if i < 0:
		return ""
	var item: String = prizes[i]
	var it: Dictionary = Cosmetics.ITEMS[item]
	var w: Dictionary = Net.my_wallet
	if w.get("owned", []).has(item):
		return "{use} %s the %s" % ["take off" if str(w.get("outfit", {}).get(it.slot, "")) == item else "wear", it.name]
	return "{use} trade %s chips for the %s" % [Chips.fmt(int(it.price)), it.name]
