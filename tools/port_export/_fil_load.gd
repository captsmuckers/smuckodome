extends RefCounted
## Shared by tools/port_export/lava_procgen.gd (not an area: the leading "_" keeps tools/port_export.gd from running it).
## games/floor_is_lava/procgen.gd preloads scripts/procgen/reach.gd, which preloads scripts/entities/player.gd, which
## names the Net / Boot autoloads and does not compile under --script. This loads the REAL procgen.gd: reach.gd's
## Player preload is swapped for an inner class holding the seven PK_ constants it reads (as tools/port_export/reach.gd
## does), the result is written to user://, and procgen.gd's Reach preload is pointed at that copy. Everything else is
## the files as they are. Also game.gd's HOLES (the fallback rooms' hatches; procgen.gd's _init takes them).

const PK_NAMES := ["PK_APEX_V", "PK_G_APEX", "PK_G_FALL", "PK_G_UP", "PK_JUMP", "PK_JUMP_CUT", "PK_JUMP_RUN"]
const PLAYER_LINE := 'const Player = preload("res://scripts/entities/player.gd")'
const REACH_LINE := 'const Reach = preload("res://scripts/procgen/reach.gd")'
const DIR := "user://port_export_fil"

var err := ""


func load_procgen() -> GDScript:
	var pk := {}
	var re := RegEx.new()
	re.compile("(?m)^const (PK_[A-Z_]+) := ([-0-9.]+)")
	for m in re.search_all(FileAccess.get_file_as_string("res://scripts/entities/player.gd")):
		if m.get_string(1) in PK_NAMES:
			pk[m.get_string(1)] = float(m.get_string(2))
	var rsrc := FileAccess.get_file_as_string("res://scripts/procgen/reach.gd")
	var psrc := FileAccess.get_file_as_string("res://games/floor_is_lava/procgen.gd")
	if pk.size() != PK_NAMES.size() or not PLAYER_LINE in rsrc or not REACH_LINE in psrc:
		err = "player.gd PK_ constants, reach.gd's Player preload or procgen.gd's Reach preload changed shape"
		return null
	var shim := "class Player:\n"
	for nm in PK_NAMES:
		shim += "\tconst %s := %s\n" % [nm, var_to_str(pk[nm])]
	DirAccess.make_dir_recursive_absolute(DIR)
	var f := FileAccess.open(DIR.path_join("reach.gd"), FileAccess.WRITE)
	f.store_string(rsrc.replace(PLAYER_LINE, shim))
	f.close()
	var scr := GDScript.new()
	scr.source_code = psrc.replace(REACH_LINE, 'const Reach = preload("%s")' % DIR.path_join("reach.gd"))
	if scr.reload() != OK:
		err = "procgen.gd did not compile with the Reach shim"
		return null
	return scr


## game.gd HOLES (parsed from the source text: game.gd itself does not compile under --script).
func holes() -> Array:
	var src := FileAccess.get_file_as_string("res://games/floor_is_lava/game.gd")
	var i := src.find("\nconst HOLES := [")
	if i < 0:
		err = "game.gd HOLES not found"
		return []
	var j := src.find("\n]\n", i)
	var body := src.substr(i + len("\nconst HOLES := "), j - i - len("\nconst HOLES := ") + 2)
	var lines := PackedStringArray()
	for l in body.split("\n"):
		var c := l.find("#")
		lines.append(l.substr(0, c) if c >= 0 else l)
	var v = str_to_var("\n".join(lines))
	if not v is Array or (v as Array).size() != 7:
		err = "game.gd HOLES did not parse"
		return []
	return v
