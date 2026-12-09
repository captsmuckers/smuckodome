extends RefCounted
## Golden cases: scripts/wallet.gd (C#: port/core/Economy/Economy.cs WalletRules + WalletStore,
## tests: port/tests/Economy/WalletRulesTests.cs, WalletStoreTests.cs).
## Nothing here touches user://: functions that read or write files are fed their text directly (marked "file
## wrapper" below: the one or two lines around the real call are repeated, with the source line), and the
## server secret is set through the script's static _secret.

const W = preload("res://scripts/wallet.gd")
const C = preload("res://scripts/cosmetics.gd")
const SRC := "scripts/wallet.gd"

var g := RandomNumberGenerator.new()
var ids: Array = []


func _pick(a: Array):
	return a[g.randi_range(0, a.size() - 1)]


## A random in-memory wallet (the shape _from returns), with ints as ints.
func _wallet() -> Dictionary:
	var w: Dictionary = W._from({})
	w.coins = _pick([0, 1, 49, 50, 60, 100, 150, 199, 200, 499, 500, 1000, 100000, g.randi_range(0, 2000), -5])
	w.owned = []
	for m in g.randi_range(0, 6):
		var id = _pick(ids)
		if not w.owned.has(id):
			w.owned.append(id)
	if g.randf() < 0.15:
		w.owned.append("old_removed_hat")
	w.outfit = {}
	for slot in C.SLOTS:
		for id in w.owned:
			if C.slot_of(id) == slot and g.randf() < 0.5:
				w.outfit[slot] = id
	w.earned = g.randi_range(0, 5000)
	w.name = _pick(["", "Smucko", "Bot Barb", "Zoë", "日本"])
	w.rev = g.randi_range(0, 40)
	w.chips = _pick([0, 10, 999, 1000, 1500, 5000, 20000, g.randi_range(0, 30000)])
	w.chips_day = _pick(["", "2026-12-07", "2026-12-08"])
	w.pity_t = _pick([0, 1765000000, g.randi_range(0, 2000000000)])
	w.chips_bought = _pick([0, 50, 200, 500, g.randi_range(0, 600)])
	w.chips_bought_day = _pick(["", "2026-12-07", "2026-12-08"])
	w.chips_cashed = _pick([0, 50, 200, 500, g.randi_range(0, 600)])
	w.chips_cashed_day = _pick(["", "2026-12-07", "2026-12-08"])
	w.chips_gift = _pick([0, 0, 120, g.randi_range(0, 3000)])
	return w


func run(w) -> void:
	g.seed = 9150
	ids = C.ITEMS.keys()
	var items: Array

	# PER_AWARD (.get(kind, 0)).
	items = []
	for k in ["win", "fame", "shame", "", "pay:5", "WIN", "other"]:
		items.append({"id": "per_award %s" % k, "in": {"kind": k}, "out": int(W.PER_AWARD.get(k, 0))})
	w.write_case("per_award", SRC, items)

	# earnings(pid, awarded).
	items = []
	var kinds := ["win", "fame", "shame", "pay:12", "pay:0", "pay:-3", "pay:abc", "pay:", "pay:7x", "pay:2.9", "other", "PAY:3", "", "pay:100"]
	for n in 400:
		var aw: Array = []
		for m in g.randi_range(0, 8):
			aw.append([g.randi_range(1, 4), _pick(["Title A", "MVP", "Own goal", ""]), _pick(kinds)])
		var pid := g.randi_range(1, 5)
		items.append({"id": "earnings#%d" % n, "in": {"pid": pid, "awarded": aw}, "out": W.earnings(pid, aw)})
	w.write_case("earnings", SRC, items)

	# length_pay / mvp_pay.
	items = []
	var secs := [-100.0, 0.0, 59.999, 60.0, 119.9, 120.0, 179.999, 180.0, 239.9, 240.0, 300.0, 1319.9, 1320.0, 1379.9,
		1380.0, 1440.0, 3600.0, 1e9]
	for n in 200:
		secs.append(g.randf_range(0.0, 1600.0))
	for s in secs:
		items.append({"id": "pay %s" % s, "in": {"seconds": s}, "out": {"length_pay": W.length_pay(s), "mvp_pay": W.mvp_pay(s)}})
	w.write_case("length_pay", SRC, items)

	# buy(w, id) -> result + the wallet after.
	items = []
	var try_ids: Array = ids.duplicate()
	try_ids.append_array(["", "nope", "Ballcap", "old_removed_hat"])
	for n in 250:
		var wl := _wallet()
		var id: String = _pick(try_ids) if g.randf() < 0.7 or wl.owned.is_empty() else _pick(wl.owned)
		var before := wl.duplicate(true)
		var r := W.buy(wl, id)
		items.append({"id": "buy#%d %s" % [n, id], "in": {"w": before, "id": id}, "out": {"result": r, "w": wl}})
	w.write_case("buy", SRC, items)

	# wear(w, slot, id).
	items = []
	for n in 200:
		var wl := _wallet()
		var slot: String = _pick(["head", "face", "back", "hat", "", "Head"])
		var id: String = ""
		match g.randi_range(0, 3):
			0: id = ""
			1: id = _pick(try_ids)
			_: id = _pick(wl.owned) if not wl.owned.is_empty() else ""
		var before := wl.duplicate(true)
		var r := W.wear(wl, slot, id)
		items.append({"id": "wear#%d %s %s" % [n, slot, id], "in": {"w": before, "slot": slot, "id": id}, "out": {"result": r, "w": wl}})
	w.write_case("wear", SRC, items)

	# buy_chips / cash_out_chips.
	items = []
	for n in 300:
		var wl := _wallet()
		var coins: int = _pick([-1, 0, 1, 10, 50, 100, 200, 300, 500, 501, g.randi_range(0, 700)])
		var day: String = _pick(["", "2026-12-07", "2026-12-08"])
		var rate: int = _pick([0, -1, 1, 10, 10, 25])
		var cap: int = _pick([0, 100, 500, 500, 1000])
		var before := wl.duplicate(true)
		if n % 2 == 0:
			var r := W.buy_chips(wl, coins, day, rate, cap)
			items.append({"id": "buy_chips#%d" % n, "in": {"op": "buy", "w": before, "coins": coins, "day": day, "rate": rate, "cap": cap, "floor": 0},
				"out": {"result": r, "w": wl}})
		else:
			var fl: int = _pick([0, 1000, 1000, 5000])
			var r := W.cash_out_chips(wl, coins, day, rate, cap, fl)
			items.append({"id": "cash_out#%d" % n, "in": {"op": "cash", "w": before, "coins": coins, "day": day, "rate": rate, "cap": cap, "floor": fl},
				"out": {"result": r, "w": wl}})
	w.write_case("chips", SRC, items)

	# _from(parsed JSON): the text is the input; Godot parses it (numbers become floats) and cleans it.
	items = []
	var texts: Array = ["{}", "[1,2]", "null", "5", "\"str\"", "{\"coins\": 5}", "{\"coins\": 5.9}", "{\"coins\": -5.9}",
		"{\"coins\": \"42\"}", "{\"coins\": \"7x\"}", "{\"coins\": \"abc\"}", "{\"coins\": true}", "{\"coins\": 1e15}",
		"{\"chips\": -50}", "{\"chips\": 12.5, \"chips_day\": 5}", "{\"name\": 5}", "{\"name\": true}", "{\"name\": \"Smucko\"}",
		"{\"owned\": [1, \"x\", true, \"x\", \"ballcap\"], \"outfit\": {\"head\": \"ballcap\"}}",
		"{\"owned\": [\"ballcap\"], \"outfit\": {\"head\": \"ballcap\", \"face\": \"glasses\"}}",
		"{\"owned\": [\"glasses\"], \"outfit\": {\"head\": \"glasses\"}}",
		"{\"owned\": [], \"outfit\": \"ballcap\"}", "{\"rev\": 7, \"earned\": 99.99}", "{\"pity_t\": 1765000000.7}",
		"{\"unknown\": 1}"]
	for n in 200:
		var wl := _wallet()
		if g.randf() < 0.3:
			wl.coins = float(wl.coins) + _pick([0.0, 0.5, 0.99])
		if g.randf() < 0.2:
			wl.erase(_pick(wl.keys()))
		if g.randf() < 0.2 and wl.has("outfit"):
			wl.outfit[_pick(["head", "face", "back"])] = _pick(try_ids)
		texts.append(JSON.stringify(wl, _pick(["", "  ", "\t"])))
	var k := 0
	for t in texts:
		var d = JSON.parse_string(t)
		items.append({"id": "from#%d" % k, "in": {"text": t}, "out": W._from(d if d is Dictionary else {})})   # file wrapper: wallet.gd:58-59
		k += 1
	w.write_case("from_json", SRC, items)

	# key_of(token).
	items = []
	for t in ["", "a", "0123456789abcdef", "Zoë日本", "token with spaces"]:
		items.append({"id": "key_of %s" % t, "in": {"token": t}, "out": W.key_of(t)})
	for n in 60:
		var t := ""
		for m in 16:
			t += "%02x" % g.randi_range(0, 255)
		items.append({"id": "key_of#%d" % n, "in": {"token": t}, "out": W.key_of(t)})
	w.write_case("key_of", SRC, items)

	# save_wallet text: rev + 1, then JSON.stringify(w, "  ") (file wrapper: wallet.gd:99 and :105).
	items = []
	for n in 60:
		var wl := _wallet()
		var before := wl.duplicate(true)
		wl.rev = int(wl.get("rev", 0)) + 1
		items.append({"id": "save#%d" % n, "in": {"w": before, "key": "k%02d" % n}, "out": {"rev": wl.rev, "text": JSON.stringify(wl, "  ")}})
	w.write_case("save_text", SRC, items)

	# Signed backups with fixed secrets: server_id, signed_copy, check_copy.
	var secrets := ["00".repeat(32), "0123456789abcdef".repeat(4), "ff".repeat(32)]
	for n in 5:
		var hx := ""
		for m in 32:
			hx += "%02x" % g.randi_range(0, 255)
		secrets.append(hx)
	items = []
	for s in secrets:
		W._secret = PackedByteArray()
		W._secret = s.hex_decode()
		items.append({"id": "server_id %s" % s, "in": {"secret": s}, "out": W.server_id()})
	w.write_case("server_id", SRC, items)

	items = []
	var checks: Array = []
	for n in 40:
		var s: String = secrets[n % secrets.size()]
		W._secret = s.hex_decode()
		var wl := _wallet()
		var key := "%032x" % g.randi()
		var copy := W.signed_copy(key, wl)
		items.append({"id": "signed#%d" % n, "in": {"secret": s, "key": key, "w": wl}, "out": copy})
		# Variants for check_copy.
		var bad_sig := copy.duplicate()
		bad_sig.sig = ("0" if str(copy.sig)[0] != "0" else "1") + str(copy.sig).substr(1)
		var tampered := copy.duplicate()
		tampered.data = str(copy.data).replace("\"name\":\"", "\"name\":\"X")
		var resigned := tampered.duplicate()
		resigned.sig = W._hmac(resigned.data)
		var other_server := copy.duplicate()
		other_server.server = "000000000000"
		var variants := [["genuine", copy, key], ["wrong key", copy, key + "x"], ["bad sig", bad_sig, key],
			["tampered", tampered, key], ["resigned", resigned, key], ["other server", other_server, key]]
		if n % 8 == 0:
			variants.append(["data empty", {"server": W.server_id(), "data": "", "sig": W._hmac("x")}, key])
			for dt in ["[1,2]", "{}", "5", "{\"key\": \"%s\"}" % key, "{\"key\": \"%s\", \"coins\": 77.7, \"owned\": [\"cone\"], \"outfit\": {\"head\": \"cone\"}}" % key]:
				variants.append(["data " + dt, {"server": W.server_id(), "data": dt, "sig": W._hmac(dt)}, key])
			variants.append(["missing fields", {"server": W.server_id()}, key])
			variants.append(["null", null, key])
			variants.append(["array", ["x"], key])
		if n == 0:
			# Length limit: data.length() > 20000 is refused even when signed.
			var base := "{\"key\": \"%s\", \"name\": \"" % key
			for want in [20000, 20001]:
				var dt: String = base + "a".repeat(want - base.length() - 2) + "\"}"
				variants.append(["len %d" % dt.length(), {"server": W.server_id(), "data": dt, "sig": W._hmac(dt)}, key])
		for v in variants:
			checks.append({"id": "check#%d %s" % [n, v[0]], "in": {"secret": s, "key": v[2], "copy": v[1]}, "out": W.check_copy(v[1], v[2])})
	w.write_case("signed_copy", SRC, items)
	w.write_case("check_copy", SRC, checks)
	W._secret = PackedByteArray()
