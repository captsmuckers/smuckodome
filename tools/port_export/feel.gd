extends RefCounted
## Golden cases: Core/Feel (C#: port/core/Feel, tests: port/tests/Feel).
##   climb:    scripts/feel/climb.gd T dumped (Vector2 -> [x, y])
##   profiles: scripts/feel/profiles.gd MOVE / CAM rows and name_of / move / cam by profile name

const Climb = preload("res://scripts/feel/climb.gd")
const Profiles = preload("res://scripts/feel/profiles.gd")


func run(w) -> void:
	# climb.gd: one item, the whole table.
	w.write_case("climb", "scripts/feel/climb.gd", [{"id": "T", "in": {}, "out": _plain(Climb.T)}])

	# profiles.gd: every row, then lookups. name_of(mode) reads mode.get("move_profile"): a Dictionary stands in for
	# the mode (Dictionary.get gives null for a missing key, like Object.get on a mode without the property).
	var items: Array = []
	for n in Profiles.MOVE:
		items.append({"id": "row " + n, "in": {"name": n}, "out": {"move": _plain(Profiles.MOVE[n]), "cam": _plain(Profiles.CAM[n])}})
	w.write_case("profile_rows", "scripts/feel/profiles.gd", items)
	items = []
	var names: Array = [null, "party", "shooter", "platformer", "", "Shooter", "PARTY", "nope", " shooter", "platformer ",
		"deadline", "lunch_wars", "0"]
	for n in names:
		var mode: Dictionary = {} if n == null else {"move_profile": n}
		var got: String = Profiles.name_of(mode)
		items.append({"id": "name_of(%s)" % JSON.stringify(n), "in": {"move_profile": n},
			"out": {"name_of": got, "move": _plain(Profiles.move(mode)), "cam": _plain(Profiles.cam(mode))}})
	items.append({"id": "name_of(null mode)", "in": {"move_profile": null, "null_mode": true},
		"out": {"name_of": Profiles.name_of(null), "move": _plain(Profiles.move(null)), "cam": _plain(Profiles.cam(null))}})
	w.write_case("profile_lookup", "scripts/feel/profiles.gd", items)


## Vector2 / Vector3 -> arrays, recursively (JSON has no vectors).
func _plain(v):
	if v is Vector2:
		return [v.x, v.y]
	if v is Vector3:
		return [v.x, v.y, v.z]
	if v is Dictionary:
		var d := {}
		for k in v:
			d[k] = _plain(v[k])
		return d
	if v is Array:
		var a: Array = []
		for x in v:
			a.append(_plain(x))
		return a
	return v
