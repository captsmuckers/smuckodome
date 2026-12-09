extends SceneTree
## Golden-data export for the Unity port (port/HARNESS.md). Runs the REAL GDScript code with fixed inputs and
## writes what it returned to port/golden/<area>/<case>.json, which the C# tests compare against.
##   tools/port_export.sh [area ...]            (the normal way)
##   godot --headless --path . --script res://tools/port_export.gd -- --no-patch [--out=/abs/dir] [area ...]
## Areas are the files tools/port_export/<area>.gd. Each has `func run(w) -> void` and calls
##   w.write_case(case_name: String, source: String, items: Array)
## once per case; every item is a Dictionary {"id": String, "in": <inputs>, "out": <results>}.
## Everything is decided by fixed seeds, so two runs write identical files. No display, no network.

const AREA_DIR := "res://tools/port_export"

var out_dir := ""
var area := ""
var cases_written := 0
var failed := false


func _initialize() -> void:
	out_dir = ProjectSettings.globalize_path("res://port/golden")
	var wanted: Array = []
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--out="):
			out_dir = a.substr(6)
		elif a.begins_with("--"):
			pass
		else:
			wanted.append(a)
	var all := _areas()
	if wanted.is_empty():
		wanted = all
	for a in wanted:
		if not a in all:
			printerr("port_export: no area '%s' (have: %s)" % [a, ", ".join(PackedStringArray(all))])
			failed = true
			continue
		_run_area(a)
	print("port_export: %d case files written to %s%s" % [cases_written, out_dir, " (WITH ERRORS)" if failed else ""])
	quit(1 if failed else 0)


func _areas() -> Array:
	var out: Array = []
	for f in DirAccess.get_files_at(AREA_DIR):
		if f.ends_with(".gd") and not f.begins_with("_"):
			out.append(f.get_basename())
	out.sort()
	return out


func _run_area(a: String) -> void:
	var scr = load(AREA_DIR.path_join(a + ".gd"))
	if scr == null:
		printerr("port_export: %s.gd did not load (parse error?)" % a)
		failed = true
		return
	area = a
	var dir := out_dir.path_join(a)
	DirAccess.make_dir_recursive_absolute(dir)
	for f in DirAccess.get_files_at(dir):   # drop stale cases: the area rewrites all of its files
		if f.ends_with(".json"):
			DirAccess.remove_absolute(dir.path_join(f))
	var before := cases_written
	var t0 := Time.get_ticks_msec()
	scr.new().run(self)
	if cases_written == before:
		printerr("port_export: area %s wrote no cases (did run() crash?)" % a)
		failed = true
	print("port_export: %-12s %3d cases  %5d ms" % [a, cases_written - before, Time.get_ticks_msec() - t0])


## One golden file. Items: [{"id": "...", "in": ..., "out": ...}, ...]. One item per line keeps diffs readable.
func write_case(case_name: String, source: String, items: Array) -> void:
	var lines := PackedStringArray()
	for it in items:
		if not (it is Dictionary and it.has("in") and it.has("out")):
			printerr("port_export: %s/%s: every item needs \"in\" and \"out\"" % [area, case_name])
			failed = true
			return
		lines.append(JSON.stringify(it, "", false, true))  # keep Godot insertion order: dict order is data (GdDict)
	var head := {"area": area, "case": case_name, "source": source, "generator": "tools/port_export/%s.gd" % area,
		"count": items.size()}
	var text := JSON.stringify(head, "", true, true)
	text = text.substr(0, text.length() - 1) + ",\"items\":[\n" + ",\n".join(lines) + "\n]}\n"
	var path := out_dir.path_join(area).path_join(case_name + ".json")
	var f := FileAccess.open(path, FileAccess.WRITE)
	if f == null:
		printerr("port_export: cannot write %s" % path)
		failed = true
		return
	f.store_string(text)
	f.close()
	cases_written += 1
