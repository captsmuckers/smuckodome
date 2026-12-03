extends RefCounted
## Casino chips: a second balance in the server wallet (scripts/wallet.gd keeps and signs the fields).
## Chips are play money and can't be given away. Smuckbucks links: the capped nightly High Rollers payout
## (night_payout), and the CASHIER window (casino/cashier.gd, since 2026-11-28): buy chips with Smuckbucks,
## cash chips above the free 1,000 back out, both capped per day.
##   chips       the balance
##   chips_day   the server day of the last daily top-up ("2026-11-28"; days turn over at 06:00)
##   pity_t      unix time of the last pity stack
##   chips_gift  FREE chips above the daily 1,000 (poker anti-dumping, 2026-12-03, see gift_of below)
## Pure functions on wallet dictionaries, so --lab=casino_wallet can test them directly.

const DAILY := 1000            # the daily top-up fills a balance up to this (never lowers one above it)
const PITY := 100              # bust out: Grandma's pity stack...
const PITY_GAP := 600          # ...at most once every 10 minutes
const PITY_BELOW := 10         # "bust" = can't cover the smallest bet
const DAY_START_H := 6         # the server day turns over at 06:00 local time
const NIGHT_PRIZES := [40, 25, 15]   # biggest stacks of the night
const DOWN_BAD := 20           # most chips lost in one night
const HOUSE_THANKS := 15       # most drinks bought
const MIN_PLAYERS := 2         # nobody can farm the board solo


static func ensure(w: Dictionary) -> void:
	if not w.has("chips"):
		w["chips"] = 0
	if not w.has("chips_day"):
		w["chips_day"] = ""
	if not w.has("pity_t"):
		w["pity_t"] = 0
	if not w.has("chips_gift"):
		w["chips_gift"] = 0


## The server day for a unix time (local clock, turning over at 06:00).
static func day_id(unix: float) -> String:
	var bias := int(Time.get_time_zone_from_system().get("bias", 0)) * 60
	return Time.get_date_string_from_unix_time(int(unix) + bias - DAY_START_H * 3600)


## Daily top-up on the first casino visit of a server day. Only profiles that have finished at least
## one match get it (a fresh profile code can't farm it). held: chips of theirs riding on the tables, which count
## (2026-12-03: bet it all on roulette, run up the stairs and back down, and the top-up came on top). Returns the
## chips added (0 = nothing).
static func top_up(w: Dictionary, day: String, held := 0) -> int:
	ensure(w)
	if str(w.chips_day) == day or int(w.get("earned", 0)) <= 0:
		return 0
	w.chips_day = day
	var add := maxi(0, DAILY - int(w.chips) - maxi(0, held))
	w.chips = int(w.chips) + add
	return add


## Bust out: 100 chips, at most once every PITY_GAP seconds. Returns the chips added.
static func pity(w: Dictionary, now: int) -> int:
	ensure(w)
	if int(w.chips) >= PITY_BELOW or now - int(w.pity_t) < PITY_GAP:
		return 0
	w.pity_t = now
	w.chips = int(w.chips) + PITY
	return PITY


# ------------------------------------------------------------------ free chips (poker anti-dumping, 2026-12-03)
## The house gives chips away: the daily 1,000 and Grandma's pity stack. The cashier only cashes chips above
## 1,000, so nobody turns their own free stack into Smuckbucks. Poker is the one place chips move between
## players, so friends could lose their free stacks to one player on purpose ("chip dumping") and that player
## could cash them out. So free chips stay free when they change hands at the poker table: a buy-in takes your
## cashable chips first, then your free ones (the first 1,000 always count as free); the poker stack remembers
## how much of it is free, every chip into the pot carries its owner's share, a pot pays out with the pot's
## share, and the free part of what you stand up with lands in chips_gift. The cashier floor is 1,000 +
## chips_gift. Free chips play like any other chip (bets, drinks, prizes, more poker): what they WIN at a house
## game is yours to cash, exactly like the daily stack's winnings; losses eat the gift first.

## chips_gift as it counts now: never more than the chips above 1,000 (held = chips of theirs riding on tables).
static func gift_of(w: Dictionary, held := 0) -> int:
	return clampi(int(w.get("chips_gift", 0)), 0, maxi(0, int(w.get("chips", 0)) + held - DAILY))


## Losses eat the gift first: called whenever the wallet changes (casino._touch).
static func norm(w: Dictionary, held := 0) -> void:
	if w.has("chips_gift"):
		w["chips_gift"] = gift_of(w, held)


## Chips the cashier may cash out: above 1,000 + the gift.
static func cashable(w: Dictionary) -> int:
	return maxi(0, int(w.get("chips", 0)) - DAILY - maxi(0, int(w.get("chips_gift", 0))))


## Free chips in a wallet: the first 1,000 (whatever they are) + the gift.
static func free_in(w: Dictionary) -> int:
	return mini(int(w.get("chips", 0)), DAILY) + maxi(0, int(w.get("chips_gift", 0)))


## `amount` chips just left this wallet for a poker stack (w.chips is already down by it): how many of them
## were free. Cashable chips go first, then free ones; the wallet keeps the rest of its free chips (the gift
## shrinks so that free chips are neither lost nor made out of thin air).
static func take_free(w: Dictionary, amount: int, _held := 0) -> int:
	var before := int(w.get("chips", 0)) + amount
	var g := maxi(0, int(w.get("chips_gift", 0)))
	var free0 := mini(before, DAILY) + g
	var cash := maxi(0, before - DAILY - g)
	var free := amount - mini(amount, cash)
	w["chips_gift"] = maxi(0, free0 - free - mini(int(w.get("chips", 0)), DAILY))
	return free


## `n` chips come back into this wallet, `free` of them free gifts (a poker stack, a pot): adds the chips and
## keeps the free ones free (the first 1,000 already count as free, so only what's above goes in the gift).
static func receive(w: Dictionary, n: int, free := 0) -> void:
	var f0 := free_in(w)
	w["chips"] = int(w.get("chips", 0)) + n
	if free > 0 or w.has("chips_gift"):
		w["chips_gift"] = maxi(0, f0 + clampi(free, 0, n) - mini(int(w.chips), DAILY))


## The High Rollers board counts chips that aren't free gifts (dumped chips don't buy a night prize).
static func board_stack(w: Dictionary) -> int:
	return int(w.get("chips", 0)) - gift_of(w)


# ------------------------------------------------------------------ the night's board
## night = {"night": day id, "rows": {wallet key: {"name", "stack", "lost", "won", "best", "drinks", "played"}}}

static func row(night: Dictionary, key: String, pname: String) -> Dictionary:
	if not night.has("rows"):
		night["rows"] = {}
	if not night.rows.has(key):
		night.rows[key] = {"name": pname, "stack": 0, "lost": 0, "won": 0, "best": 0, "drinks": 0, "played": false}
	var r: Dictionary = night.rows[key]
	if pname != "":
		r.name = pname
	return r


## Who gets what for a finished night: [[key, smuckbucks, title], ...]. Needs MIN_PLAYERS who played.
static func night_payout(night: Dictionary) -> Array:
	var rows: Dictionary = night.get("rows", {})
	var played: Array = []
	for k in rows:
		if bool(rows[k].get("played", false)):
			played.append(k)
	if played.size() < MIN_PLAYERS:
		return []
	var out: Array = []
	var by_stack := played.duplicate()
	by_stack.sort_custom(func(a, b): return int(rows[a].stack) > int(rows[b].stack) or (int(rows[a].stack) == int(rows[b].stack) and str(a) < str(b)))
	for i in mini(NIGHT_PRIZES.size(), by_stack.size()):
		if int(rows[by_stack[i]].stack) > 0:
			out.append([by_stack[i], NIGHT_PRIZES[i], "High Roller #%d" % (i + 1)])
	var lost := _top(rows, played, "lost")
	if lost != "":
		out.append([lost, DOWN_BAD, "DOWN BAD"])
	var drinks := _top(rows, played, "drinks")
	if drinks != "":
		out.append([drinks, HOUSE_THANKS, "THE HOUSE THANKS YOU"])
	return out


static func _top(rows: Dictionary, keys: Array, field: String) -> String:
	var best := ""
	var bv := 0
	for k in keys:
		var v := int(rows[k].get(field, 0))
		if v > bv or (v == bv and v > 0 and str(k) < best):
			bv = v
			best = str(k)
	return best


## The High Rollers board text.
static func board_text(night: Dictionary) -> String:
	var rows: Dictionary = night.get("rows", {})
	var lines: Array = ["HIGH ROLLERS", "tonight"]
	var ks := rows.keys()
	ks.sort_custom(func(a, b): return int(rows[a].stack) > int(rows[b].stack))
	var n := 0
	for k in ks:
		if not bool(rows[k].get("played", false)):
			continue
		n += 1
		if n > 5:
			break
		lines.append("%d. %s  %s" % [n, rows[k].name, fmt(int(rows[k].stack))])
	if n == 0:
		lines.append("")
		lines.append("Nobody yet. Go lose some chips.")
	var best := _top(rows, ks, "best")
	var lost := _top(rows, ks, "lost")
	var dr := _top(rows, ks, "drinks")
	lines.append("")
	if best != "":
		lines.append("Biggest win: %s %s" % [rows[best].name, fmt(int(rows[best].best))])
	if lost != "":
		lines.append("DOWN BAD: %s (-%s)" % [rows[lost].name, fmt(int(rows[lost].lost))])
	if dr != "":
		lines.append("THE HOUSE THANKS YOU: %s" % rows[dr].name)
	lines.append("Paid at 6 AM: +40 / +25 / +15 Smuckbucks")
	return "\n".join(PackedStringArray(lines))


## 12345 -> "12,345"
static func fmt(n: int) -> String:
	var s := str(absi(n))
	var out := ""
	while s.length() > 3:
		out = "," + s.substr(s.length() - 3) + out
		s = s.substr(0, s.length() - 3)
	return ("-" if n < 0 else "") + s + out
