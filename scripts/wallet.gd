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
	return "user://wallets_lab/" if Net.lab != "" else "user://wallets/"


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
	var w := {"coins": START_COINS, "owned": [], "outfit": {}, "earned": 0, "name": ""}
	var f := FileAccess.open(dir() + key + ".json", FileAccess.READ)
	if f != null:
		var d = JSON.parse_string(f.get_as_text())
		if d is Dictionary:
			w.coins = int(d.get("coins", START_COINS))
			w.earned = int(d.get("earned", 0))
			w.name = str(d.get("name", ""))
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
	if not w.owned.has(id):
		var p := Cosmetics.price(id)
		if int(w.coins) < p:
			return "Not enough Smuckbucks (%d more)." % (p - int(w.coins))
		w.coins = int(w.coins) - p
		w.owned.append(id)
	w.outfit[Cosmetics.slot_of(id)] = id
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
