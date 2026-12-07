extends "res://scripts/lobby/part.gd"
## Base for one casino game (slots, roulette, the bar...): a child node of the Casino part with the same
## name on every peer, so its RPCs line up. The casino calls build() on every peer, server_start() and
## tick(dt) on the server, prompt(p) / seat_prompt(p) on the client for your own player.
## Bets always go through casino.try_bet(pid, id, kind, amount), which checks everything (window, range,
## legal kind, chip step, balance, table limit, rate) and moves the chips into this table's escrow.

const L = preload("res://scripts/lobby/casino/layout.gd")
const Chips = preload("res://scripts/lobby/casino/chips.gd")

var casino          # the Casino part
var id := ""        # table id (bets)
var steps: Array = [25]   # legal bet sizes ([] = any whole number from bet_min to bet_max: a keypad table)
var bet_min := 1
var bet_max := 100
var limit := 1000   # most one player can have on this table at once
var btn             # the casino's machine buttons (casino/buttons.gd), set before build()
const Buttons = preload("res://scripts/lobby/casino/buttons.gd")
const Keypad = preload("res://scripts/lobby/casino/keypad.gd")
const Help = preload("res://scripts/lobby/casino/help.gd")


## Server: is this table taking bets right now?
func betting_open() -> bool:
	return false


## Server: is this player close enough to bet here?
func in_range(_p) -> bool:
	return false


## Server: is `kind` a bet this table takes?
func legal(_kind: String) -> bool:
	return false


## Server: a bet passed every check and its chips are in escrow.
func on_bet(_pid: int, _kind: String, _amount: int) -> void:
	pass


## Client: the game card for your own player while you're at this table, or {} when you aren't. Every
## casino game shows the same card (casino.gd draws it: the casino's one prompt pill):
##   {"title": "ROULETTE", "how": how to play in one line, "bet": your bet / what's riding,
##    "keys": what the buttons do right now ({use} {grab} placeholders), "hot": true = a status worth shouting}
func panel(_p) -> Dictionary:
	return {}


## Server: one of this table's machine buttons was pressed (buttons.gd checked range, sight, rate and
## button_enabled first). bid is the table's own button id.
func on_button(_pid: int, _bid: String) -> void:
	pass


## Server: may this player press this button now? (A refused press changes nothing.)
func button_enabled(_pid: int, _bid: String) -> bool:
	return true


## Server: whose place this is (0 = nobody's): buttons.gd won't let anyone else step into it, even while its
## owner steps back for a moment (2026-12-03, fair play). place: "s2", "m1"... ("" = a one-place table).
func owner_of(_place: String) -> int:
	return 0


## Client: draw this button lit (it's legal for me now)?
func button_lit(_bid: String) -> bool:
	return true


## Client: the game's short name on the "[LMB] Play" label (buttons.gd), from its {scores} card.
func play_name() -> String:
	var t: Dictionary = Help.TABLES.get(id, {})
	return str(t.get("name", id.to_upper()))


## Client: does a click on this place's PLAY zone do anything for me now (buttons.gd: no prompt if not)?
## Seated in one of this table's seats (the pinball's lockdown bar), its zones would only say "Play" for the
## machine you're already at.
func zone_useful(_place: String) -> bool:
	var s: Array = casino.me.get("seat", []) if casino != null else []
	return s.is_empty() or str(s[0]) != id


## Client: chips of mine riding on this table (from the casino's state for me).
func riding() -> int:
	return int(casino.me.get("held", {}).get(id, 0))


## Client: the prompt while seated at this table (in one of its seats).
func seat_prompt(_p) -> String:
	return ""


## Server: someone slapped someone (a: slapper, b: the one hit).
func on_slap(_a, _b) -> void:
	pass


## Server: this player has left the server with chips on this table. true = nothing of theirs here is decided
## yet: drop their bets, and the casino gives the escrow back now. false = their chips are already riding on an
## outcome (a spin under way, cards dealt, a ball in the air, a draw shown): the table settles them as usual and
## casino.settle pays a win into their wallet file. (Refunding a bet that's already riding was a free roll: watch
## the wheel, quit before a loss lands and get the stake back, keep every win. Bug pass, 2026-12-03.)
func on_gone(_pid: int) -> bool:
	return true


## Server: someone got up from (or was knocked off) seat idx of this table.
func on_stand(_pid: int, _idx: int) -> void:
	pass


# ------------------------------------------------------------------ helpers

## (casino_load counts what the casino sends: every bcast reaches every client.)
func bcast(method: String, args: Array) -> void:
	if not is_inside_tree():
		return   # (the lobby closing: casino.teardown pays Rec Room rounds out after the tables have left the tree)
	if casino != null and casino.count_bytes:
		var n := var_to_bytes(args).size() + 12
		casino.sent_bytes += n
		casino.by_method[id + "." + method] = int(casino.by_method.get(id + "." + method, 0)) + n
	super(method, args)


func to_peer(pid: int, method: String, args: Array) -> void:
	if not is_inside_tree():
		return
	if casino != null and casino.count_bytes:
		casino.sent_bytes += (var_to_bytes(args).size() + 12) / maxi(1, mode.players().size())
	super(pid, method, args)


## Only clients that have the casino built (casino_area.gd).
func _peer_ok(pid: int) -> bool:
	return casino == null or casino._peer_ok(pid)


func _spec_ok(pid: int) -> bool:
	return casino != null and casino._spec_ok(pid)


func pressed(pid: int) -> int:
	return casino.pressed_of(pid)


func buttons(pid: int) -> int:
	return casino.buttons_of(pid)


func chips(pid: int) -> int:
	return casino.chips_of(pid)


## A short line for everyone inside the casino (big wins, the jackpot...). At most one every 10 s.
func callout(text: String) -> void:
	casino.callout(text)


## Everyone inside the casino.
func inside_players() -> Array:
	return casino.inside_players()
