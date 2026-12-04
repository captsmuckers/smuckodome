extends RefCounted
## Tower Wars sounds (Line Tower Wars and Team Line Tower Wars, every race), played on each client from
## what it already gets: the shot list in the pest packet (who fired at whom), pests vanishing, its own
## yard's state. No extra network traffic.
##
## A shot = a launch sound by the gadget's damage type at the gadget (water squirt, impact thump, fire
## whoosh, zap buzz, toxic splort), then its special at the target: splash, chain crackle, stun bonk,
## chill tinkle, trampoline boing, or a soft hit. Dozens fire at once, so: shots more than NEAR metres from
## the camera are skipped, scripts/audio.gd rate-limits each event and caps its voices (GAPS / VOICES,
## and all "ltw_" sounds together), and sizes stay small.

const Audio = preload("res://scripts/audio.gd")
const NEAR := 32.0
const FIRE := {"water": "ltw_water", "impact": "ltw_impact", "fire": "ltw_fire", "zap": "ltw_zap", "toxic": "ltw_toxic"}


## A gadget fired (S = its stat dict: dt, splash, chain, stun, chill, back, dot...).
static func fire(at: Vector3, S: Dictionary) -> void:
	if not Audio.near(at, NEAR):
		return
	var dt := str(S.get("dt", "impact"))
	var big := _num(S.get("dmg", 10.0))
	var size := clampf(0.35 + big / 220.0, 0.35, 0.8)
	Audio.at(str(FIRE.get(dt, "ltw_impact")), at, size, clampf(1.15 - big / 900.0, 0.8, 1.15))


## What the shot does where it lands.
static func hit(to: Vector3, S: Dictionary) -> void:
	if not Audio.near(to, NEAR):
		return
	var ev := "ltw_hit"
	if _has(S, "stun"):
		ev = "ltw_stun"
	elif _num(S.get("chain", 0)) > 1.0:
		ev = "ltw_chain"
	elif _has(S, "back"):
		ev = "ltw_boing"
	elif _has(S, "splash"):
		ev = "splash" if str(S.get("dt", "")) == "water" else "ltw_splash"
	elif _has(S, "chill"):
		ev = "ltw_chill"
	Audio.at(ev, to, 0.5)


## A pest died (not a leak): a pop where it was; its killer's owner hears a little gold tick.
static func pest_died(at: Vector3, mine: bool) -> void:
	if Audio.near(at, NEAR + 10.0):
		Audio.at("ltw_pop", at, 0.55, randf_range(0.9, 1.25))
	if mine:
		Audio.ui("ltw_gold", 0.45)


## A pest got into your house (your yard only).
static func leak() -> void:
	Audio.ui("ltw_leak", 0.8)


static func income() -> void:
	Audio.ui("ltw_income", 0.7)


static func research_done() -> void:
	Audio.ui("ltw_research", 0.8)


## A boss walked in at a gate: a truck horn there (Team's HOA board: a whistle), as a UI sound in your yard.
static func boss(at: Vector3, mine: bool, ev := "truck_horn") -> void:
	if mine:
		Audio.ui(ev, 0.6)
	else:
		Audio.at(ev, at, 0.8)


## A stat value: a number, or (Team's splash = [radius, share], per-level lists) its first entry.
static func _num(v) -> float:
	if v is Array:
		return float(v[0]) if not (v as Array).is_empty() else 0.0
	return float(v) if (v is float or v is int) else 0.0


static func _has(S: Dictionary, key: String) -> bool:
	return _num(S.get(key, 0.0)) > 0.0
