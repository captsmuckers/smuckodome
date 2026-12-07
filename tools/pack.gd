extends SceneTree
## Builds the game content pack (all scripts and scenes) without needing export templates.
##   godot --headless --path . -s tools/pack.gd -- --out=build/content.pck --version=2026.11.27-abc123
## The pack is what the server runs (--main-pack) and what friends' games download when it changes.

const SKIP_DIRS := [".git", ".godot", "build", "tools", "server"]


func _init() -> void:
	var opts := {}
	for a in OS.get_cmdline_user_args():
		var kv := a.trim_prefix("--").split("=", true, 1)
		opts[kv[0]] = kv[1] if kv.size() > 1 else ""
	var out := str(opts.get("out", "build/content.pck"))
	var version := str(opts.get("version", Time.get_datetime_string_from_system().replace(":", "")))
	DirAccess.make_dir_recursive_absolute(out.get_base_dir())
	var files: Array = []
	_walk("res://", files)
	# Imported assets: changed models/textures/sounds keep their file names, and friends' .exes already
	# hold imports of the OLD versions. Shipping the .import files plus .godot/imported makes the update
	# win (without them a re-imported character or recoloured texture would silently stay old).
	_walk_imported("res://.godot/imported", files)
	for extra in ["res://.godot/uid_cache.bin", "res://.godot/global_script_class_cache.cfg"]:
		if FileAccess.file_exists(extra):
			files.append(extra)
	var tmp := OS.get_cache_dir().path_join("sd_version.txt")
	var f := FileAccess.open(tmp, FileAccess.WRITE)
	f.store_string(version)
	f.close()
	var pk := PCKPacker.new()
	if pk.pck_start(out) != OK:
		printerr("Can't write ", out)
		quit(1)
		return
	# Exported games remap scripts/scenes to the copies compiled into the .exe (x.gd.remap -> .gdc).
	# Ship our own remaps pointing at the new sources, or old .exes would keep running their old code.
	var remap_dir := OS.get_cache_dir().path_join("sd_remaps")
	DirAccess.make_dir_recursive_absolute(remap_dir)
	var n_remap := 0
	for path in files:
		pk.add_file(path, ProjectSettings.globalize_path(path))
		if path.ends_with(".gd") or path.ends_with(".tscn") or path.ends_with(".tres"):
			var tmp_r := remap_dir.path_join("r%d.remap" % n_remap)
			var rf := FileAccess.open(tmp_r, FileAccess.WRITE)
			rf.store_string("[remap]\n\npath=\"%s\"\n" % path)
			rf.close()
			pk.add_file(path + ".remap", tmp_r)
			n_remap += 1
	pk.add_file("res://version.txt", tmp)
	pk.flush()
	print("Packed %d files (+%d remaps) into %s (version %s)" % [files.size() + 1, n_remap, out, version])
	quit()


## (.txt data the game reads at runtime: audio/music.txt = which track plays where, CREDITS.txt. Missing it
## from the pack (before 2026-12-03) left clients installed before v0.11.0 with no music at all.)
func _walk(dir: String, out: Array) -> void:
	var d := DirAccess.open(dir)
	if d == null:
		return
	d.include_hidden = false
	for sub in d.get_directories():
		if not (dir == "res://" and SKIP_DIRS.has(sub)):   # top-level only (scripts/server is game code)
			_walk(dir.path_join(sub), out)
	for fn in d.get_files():
		if dir == "res://clips":   # gameplay clips (gitignored; scripts/clips.gd): only when this machine has them
			if fn.ends_with(".ogv") or fn.ends_with(".sdclip") or fn == "manifest.json":
				out.append(dir.path_join(fn))
			continue
		if (fn.ends_with(".import") and (dir.begins_with("res://models") or dir.begins_with("res://ui") or dir.begins_with("res://games") or dir.begins_with("res://audio"))) or fn.ends_with(".glb") or (fn.ends_with(".png") and (dir.begins_with("res://models") or dir.begins_with("res://ui") or dir.begins_with("res://games"))) or fn.ends_with(".ogg") or (fn.ends_with(".txt") and (dir.begins_with("res://audio") or dir.begins_with("res://models") or dir.begins_with("res://ui") or dir.begins_with("res://games"))) or fn.ends_with(".gd") or fn.ends_with(".gdshader") or fn.ends_with(".gdshaderinc") or fn.ends_with(".uid") or fn.ends_with(".tscn") or fn.ends_with(".tres") or fn == "project.godot":
			out.append(dir.path_join(fn))



func _walk_imported(dir: String, out: Array) -> void:
	var d := DirAccess.open(dir)
	if d == null:
		return
	for fn in d.get_files():
		if fn.ends_with(".md5"):
			continue   # editor bookkeeping only
		out.append(dir.path_join(fn))
