extends Node
## Autoload #1 ("Boot"). Keep this tiny and stable: it ships inside the game .exe and can't be updated by a pack.
## Before any other game script loads, it mounts the downloaded content pack over the built-in files,
## so friends get new modes from the server without reinstalling.
##   --no-patch          ignore downloaded content
##   --patch=FILE        use this pack instead (tests)
##   --use-patch         also use downloaded content when running from the editor binary

const PATCH := "user://content/content.pck"

var patch_path := PATCH
var patched := false
var enabled := false   # can this copy of the game take downloaded content at all?


func _init() -> void:
	var on := not OS.has_feature("editor")
	for a in OS.get_cmdline_user_args():
		if a == "--no-patch":
			on = false
		elif a == "--use-patch":
			on = true
		elif a.begins_with("--patch="):
			patch_path = abs_path(a.substr(8))
			on = true
	enabled = on
	if OS.has_feature("server_gui") and not _has_patch_arg():
		# The server app runs content.pck from beside the exe, via a private copy so content.pck can be
		# replaced (or self-updated) while it runs.
		var src := abs_path("content.pck")
		if FileAccess.file_exists(src):
			var run := abs_path("run")
			DirAccess.make_dir_recursive_absolute(run)
			var d := DirAccess.open(run)
			if d != null:
				for f in d.get_files():
					if f.ends_with(".pck"):
						d.remove(f)   # fails harmlessly for copies a running lobby still uses
			patch_path = run.path_join("content-%d.pck" % int(Time.get_unix_time_from_system() * 1000.0))
			DirAccess.copy_absolute(src, patch_path)
			on = true
	if on and FileAccess.file_exists(patch_path):
		patched = ProjectSettings.load_resource_pack(patch_path, true)
		print("[boot] content pack %s: %s" % [patch_path, "loaded" if patched else "FAILED"])


static func _has_patch_arg() -> bool:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--patch=") or a == "--no-patch":
			return true
	return false


## Exported builds don't read relative paths from the working directory, so resolve them next to the exe
## (the server's start script runs from the exe's folder). Source runs keep working-directory semantics.
static func abs_path(p: String) -> String:
	if p.is_absolute_path() or p.begins_with("res://") or p.begins_with("user://") or OS.has_feature("editor"):
		return p
	return OS.get_executable_path().get_base_dir().path_join(p)


## The content version baked in by tools/pack.gd ("dev" when running from source).
static func content_version() -> String:
	if FileAccess.file_exists("res://version.txt"):
		return FileAccess.get_file_as_string("res://version.txt").strip_edges()
	return "dev"
