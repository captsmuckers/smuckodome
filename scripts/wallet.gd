extends RefCounted
## Smuckbucks wallets, kept on the server that hosts the lobby (your Windows server, or whoever
## pressed Host Here). One small JSON file per player in user://wallets/, keyed by a hash of a
## random token the player's game made the first time it ran (user://settings.cfg [profile] token).
## So your coins follow your computer, not your name, and nobody can spend them by typing your name.

const Cosmetics = preload("res://scripts/cosmetics.gd")

const START_COINS := 150
## Every finished game (not the lobby): everyone who played gets PLAYED, plus per award.
const PLAYED := 10
const PER_AWARD := {"win": 30, "fame": 15, "shame": 20}   # chaos pays


static func dir() -> String:
	return "user://wallets%s/" % lab_tag()


## "" in real games; in labs "_lab_<port>" (from --port=), so lab runs on different ports (parallel
## workers in tools/lab_parallel.sh, other worktrees) never share wallet files, the key or backups.
static func lab_tag() -> String:
	if Net.lab == "":
		return ""
	for a in OS.get_cmdline_user_args():
		if str(a).begins_with("--port=") and str(a).substr(7).is_valid_int():
			return "_lab_%d" % int(str(a).substr(7))
	return "_lab"


static func key_of(token: String) -> String:
	return token.sha256_text().substr(0, 32)


static func local_token() -> String:
	var cfg := ConfigFile.new()
	cfg.load("user://settings.cfg")
	var t := str(cfg.get_value("profile", "token", ""))
	if t.length() < 16:
		t = Crypto.new().generate_random_bytes(16).hex_encode()
		cfg.set_value("profile", "token", t)
		cfg.save("user://settings.cfg")
	return t


static func load_wallet(key: String) -> Dictionary:
	var f := FileAccess.open(dir() + key + ".json", FileAccess.READ)
	var d = JSON.parse_string(f.get_as_text()) if f != null else null
	return _from(d if d is Dictionary else {})


## A wallet from saved / backed-up data, cleaned up.
static func _from(d: Dictionary) -> Dictionary:
	var w := {"coins": START_COINS, "owned": [], "outfit": {}, "earned": 0, "name": "", "rev": 0, "chips": 0, "chips_day": "", "pity_t": 0}
	# The casino cashier (scripts/lobby/casino/cashier.gd): Smuckbucks spent on chips on server day chips_bought_day.
	w["chips_bought"] = 0
	w["chips_bought_day"] = ""
	w["chips_cashed"] = 0          # ...and Smuckbucks cashed out of chips on server day chips_cashed_day
	w["chips_cashed_day"] = ""
	if not d.is_empty():
		w.coins = int(d.get("coins", START_COINS))
		# Casino chips (scripts/lobby/casino/chips.gd): play money, never converted to coins.
		w.chips = maxi(0, int(d.get("chips", 0)))
		w.chips_day = str(d.get("chips_day", ""))
		w.pity_t = int(d.get("pity_t", 0))
		w.chips_bought = maxi(0, int(d.get("chips_bought", 0)))
		w.chips_bought_day = str(d.get("chips_bought_day", ""))
		w.chips_cashed = maxi(0, int(d.get("chips_cashed", 0)))
		w.chips_cashed_day = str(d.get("chips_cashed_day", ""))
		w.earned = int(d.get("earned", 0))
		w.name = str(d.get("name", ""))
		w.rev = int(d.get("rev", 0))
		for id in d.get("owned", []):
			# Keep ids this version doesn't know (renamed / removed in an update): never lose a purchase.
			if not w.owned.has(str(id)):
				w.owned.append(str(id))
		w.outfit = Cosmetics.clean(d.get("outfit", {}))
	# Only wear what you own.
	for slot in w.outfit.keys():
		if not w.owned.has(w.outfit[slot]):
			w.outfit.erase(slot)
	return w


## Written to a temp file first, then swapped in, so a crash mid-save can't corrupt a wallet.
static func save_wallet(key: String, w: Dictionary) -> void:
	w.rev = int(w.get("rev", 0)) + 1   # every save is a newer version (backups compare this)
	DirAccess.make_dir_recursive_absolute(dir())
	var path := dir() + key + ".json"
	var f := FileAccess.open(path + ".tmp", FileAccess.WRITE)
	if f == null:
		return
	f.store_string(JSON.stringify(w, "  "))
	f.close()
	if FileAccess.file_exists(path):
		DirAccess.remove_absolute(path)
	DirAccess.rename_absolute(path + ".tmp", path)


## Coins earned for one finished game from its awards ([peer, title, kind] rows).
static func earnings(pid: int, awarded: Array) -> int:
	var n := PLAYED
	for a in awarded:
		if int(a[0]) == pid:
			n += int(PER_AWARD.get(str(a[2]), 0))
	return n


## Buy (if needed) and wear. Returns "" on success or why not.
static func buy(w: Dictionary, id: String) -> String:
	if not Cosmetics.valid(id):
		return "That's not in the shop."
	if not w.owned.has(id) and Cosmetics.currency(id) == "chips":
		return "That one's only at the casino prize counter."
	if not w.owned.has(id):
		var p := Cosmetics.price(id)
		if int(w.coins) < p:
			return "Not enough Smuckbucks (%d more)." % (p - int(w.coins))
		w.coins = int(w.coins) - p
		w.owned.append(id)
	w.outfit[Cosmetics.slot_of(id)] = id
	return ""


## The casino cashier: buy chips with Smuckbucks, one way (the rules and the tunables live in
## scripts/lobby/casino/cashier.gd). `coins` Smuckbucks become coins * rate chips; at most `cap` Smuckbucks
## per server `day`. Everything is checked first, then the coins go out and the chips come in together, so
## a refusal changes nothing. "" = done; else "amount", "cap" or "coins". The caller saves and re-signs.
static func buy_chips(w: Dictionary, coins: int, day: String, rate: int, cap: int) -> String:
	if coins <= 0 or rate <= 0 or day == "":
		return "amount"
	var spent := int(w.get("chips_bought", 0)) if str(w.get("chips_bought_day", "")) == day else 0
	if spent + coins > cap:
		return "cap"
	if int(w.get("coins", 0)) < coins:
		return "coins"
	w["coins"] = int(w.coins) - coins
	w["chips"] = int(w.get("chips", 0)) + coins * rate
	w["chips_bought_day"] = day
	w["chips_bought"] = spent + coins
	return ""


## The casino cashier, the other way: `coins` Smuckbucks out of coins * rate chips. Only chips above `floor`
## (the free daily top-up) can go, at most `cap` Smuckbucks per server `day`. All checks first, then both
## balances change together. "" = done; else "amount", "cap" or "chips". The caller saves and re-signs.
static func cash_out_chips(w: Dictionary, coins: int, day: String, rate: int, cap: int, floor: int) -> String:
	if coins <= 0 or rate <= 0 or day == "":
		return "amount"
	var done := int(w.get("chips_cashed", 0)) if str(w.get("chips_cashed_day", "")) == day else 0
	if done + coins > cap:
		return "cap"
	if int(w.get("chips", 0)) - coins * rate < floor:
		return "chips"
	w["chips"] = int(w.chips) - coins * rate
	w["coins"] = int(w.get("coins", 0)) + coins
	w["chips_cashed_day"] = day
	w["chips_cashed"] = done + coins
	return ""


## Wear something you own, or id "" to take off whatever is in that slot.
static func wear(w: Dictionary, slot: String, id: String) -> String:
	if not Cosmetics.SLOTS.has(slot):
		return "?"
	if id == "":
		w.outfit.erase(slot)
		return ""
	if not w.owned.has(id) or Cosmetics.slot_of(id) != slot:
		return "You don't own that yet."
	w.outfit[slot] = id
	return ""


# ------------------------------------------------------------------ signed backups on the player's PC
## After every change the server sends the player a copy of their wallet, signed with the server's
## secret key (HMAC-SHA256), and the game keeps it (user://wallet_backups/<server id>.json). If the
## server ever loses a wallet, or is restored from an older backup, the player's copy brings it back
## when they join: the server takes it if the signature checks out and it's newer (higher rev).
## Players can't edit their copy (the signature would break) or invent one.
## The key lives in user://wallet_secret.txt on the server: back it up along with the wallets folder.

static var _secret := PackedByteArray()


static func secret() -> PackedByteArray:
	if not _secret.is_empty():
		return _secret
	var path := "user://wallet_secret%s.txt" % lab_tag()
	var f := FileAccess.open(path, FileAccess.READ)
	var hex := f.get_as_text().strip_edges() if f != null else ""
	if hex.length() != 64 or not hex.is_valid_hex_number():
		hex = Crypto.new().generate_random_bytes(32).hex_encode()
		var w := FileAccess.open(path, FileAccess.WRITE)
		if w != null:
			w.store_string(hex)
	_secret = hex.hex_decode()
	return _secret


## Short public id of this server's key (which backup belongs to which server).
static func server_id() -> String:
	return secret().hex_encode().sha256_text().substr(0, 12)


static func _hmac(text: String) -> String:
	return Crypto.new().hmac_digest(HashingContext.HASH_SHA256, secret(), text.to_utf8_buffer()).hex_encode()


## The signed copy the player keeps. The exact signed text travels as a string, so nothing re-encodes it.
static func signed_copy(key: String, w: Dictionary) -> Dictionary:
	var data := JSON.stringify({"key": key, "rev": int(w.rev), "coins": int(w.coins), "owned": w.owned,
		"outfit": w.outfit, "earned": int(w.get("earned", 0)), "name": str(w.get("name", "")),
		"chips": int(w.get("chips", 0)), "chips_day": str(w.get("chips_day", "")), "pity_t": int(w.get("pity_t", 0)),
		"chips_bought": int(w.get("chips_bought", 0)), "chips_bought_day": str(w.get("chips_bought_day", "")),
		"chips_cashed": int(w.get("chips_cashed", 0)), "chips_cashed_day": str(w.get("chips_cashed_day", ""))})
	return {"server": server_id(), "data": data, "sig": _hmac(data)}


## A player's backup for this server, if it's genuine and theirs; otherwise {}.
static func check_copy(copy, key: String) -> Dictionary:
	if not (copy is Dictionary) or str(copy.get("server", "")) != server_id():
		return {}
	var data := str(copy.get("data", ""))
	if data == "" or data.length() > 20000 or str(copy.get("sig", "")) != _hmac(data):
		return {}
	var d = JSON.parse_string(data)
	if not (d is Dictionary) or str(d.get("key", "")) != key:
		return {}
	return _from(d)


## Client: keep the newest signed copy from each server we play on.
static func keep_copy(copy: Dictionary) -> void:
	var sid := str(copy.get("server", ""))
	if sid.length() != 12 or not sid.is_valid_hex_number():
		return
	var d := "user://wallet_backups%s/" % lab_tag()
	DirAccess.make_dir_recursive_absolute(d)
	var f := FileAccess.open(d + sid + ".json.tmp", FileAccess.WRITE)
	if f == null:
		return
	f.store_string(JSON.stringify(copy))
	f.close()
	if FileAccess.file_exists(d + sid + ".json"):
		DirAccess.remove_absolute(d + sid + ".json")
	DirAccess.rename_absolute(d + sid + ".json.tmp", d + sid + ".json")


## Client: every copy we have, {server id: copy}, sent along when joining.
static func my_copies() -> Dictionary:
	var out := {}
	var d := "user://wallet_backups%s/" % lab_tag()
	var da := DirAccess.open(d)
	if da == null:
		return out
	for fn in da.get_files():
		if fn.ends_with(".json") and out.size() < 8:
			var f := FileAccess.open(d + fn, FileAccess.READ)
			var c = JSON.parse_string(f.get_as_text()) if f != null else null
			if c is Dictionary:
				out[str(c.get("server", ""))] = c
	return out
