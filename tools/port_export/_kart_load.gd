extends RefCounted
## Shared by the kart exporters (tools/port_export/kart_*.gd; not an area: the leading "_" keeps
## tools/port_export.gd from running it).
## scripts/modes/kart/track.gd preloads scripts/build.gd, and kit.gd / court / alley / park / space name the Net
## autoload (Net.dedicated, only around scenery and lights), so they do not compile under --script. Like
## _fil_load.gd, this writes copies of the REAL files to user:// with exactly two kinds of change: `Net.dedicated`
## reads a shim (true: no lights, no meshes), and the preload / extends paths of build.gd, track.gd and kit.gd point
## at the copies. Every line else is the file as it is. Any shape change fails loudly.

const DIR := "user://port_export_kart"
const IDS := ["court", "park", "alley", "beach", "jungle", "factory", "harbour", "snow", "neon", "haunted", "volcano", "space"]
const KART := "res://scripts/modes/kart/"

var err := ""
var _scripts := {}


func _copy(src_path: String, dst_name: String) -> bool:
	var t := FileAccess.get_file_as_string(src_path)
	if t == "":
		err = "can't read " + src_path
		return false
	t = t.replace("Net.dedicated", "preload(\"%s\").dedicated" % DIR.path_join("net_shim.gd"))
	t = t.replace("res://scripts/build.gd", DIR.path_join("build.gd"))
	t = t.replace(KART + "track.gd", DIR.path_join("track.gd")).replace(KART + "kit.gd", DIR.path_join("kit.gd"))
	if "Net." in t.replace("preload(\"%s\")" % DIR.path_join("net_shim.gd"), ""):
		err = "%s names Net beyond Net.dedicated: extend _kart_load.gd" % src_path
		return false
	var f := FileAccess.open(DIR.path_join(dst_name), FileAccess.WRITE)
	f.store_string(t)
	f.close()
	return true


func prepare() -> bool:
	DirAccess.make_dir_recursive_absolute(DIR)
	var shim := FileAccess.open(DIR.path_join("net_shim.gd"), FileAccess.WRITE)
	shim.store_string("extends RefCounted\nstatic var dedicated := true\n")
	shim.close()
	if not _copy("res://scripts/build.gd", "build.gd"):
		return false
	for f in ["track", "kit"] + IDS:
		if not _copy(KART + f + ".gd", f + ".gd"):
			return false
	return true


## A new track of this id, set up (define(), cum, lap_len, auto pads), off the scene tree.
func track(id: String):
	if not _scripts.has(id):
		var s = load(DIR.path_join(id + ".gd"))
		if s == null:
			err = "track %s did not compile" % id
			return null
		_scripts[id] = s
	var t = _scripts[id].new()
	t.setup(null)
	return t


static func v2(v: Vector2) -> Array:
	return [v.x, v.y]


static func v3(v: Vector3) -> Array:
	return [v.x, v.y, v.z]


## Any track value as plain JSON (Vector2 -> [x, y], Rect2 -> [x, y, w, h], nested arrays / dictionaries).
static func j(v):
	if v is Vector2:
		return v2(v)
	if v is Vector3:
		return v3(v)
	if v is Rect2:
		return [v.position.x, v.position.y, v.size.x, v.size.y]
	if v is Color:
		return [v.r, v.g, v.b, v.a]
	if v is Array or v is PackedFloat32Array or v is PackedVector2Array:
		var o: Array = []
		for x in v:
			o.append(j(x))
		return o
	if v is Dictionary:
		var d := {}
		for k in v:
			if k == "prop":
				continue   # (a crosser's live prop: server-side, not data)
			d[str(k)] = j(v[k])
		return d
	return v
