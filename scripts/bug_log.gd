extends Logger
## Keeps the last lines this process printed and the last errors it hit, for bug reports
## (scripts/bugs.gd). Installed once from Net._ready(); Godot calls it from any thread, so it locks.
##   BugLog.install()      start capturing (idempotent)
##   BugLog.recent(n)      the last n printed lines (oldest first)
##   BugLog.errors(n)      the last n errors / SCRIPT ERRORs, one line each

const KEEP := 120
const KEEP_ERR := 20

## The server's bug report file (scripts/bugs.gd; labs point it elsewhere).
static var file_path := "user://bug_reports.jsonl"
static var _me = null
static var _lines: Array = []
static var _errs: Array = []
static var _lock := Mutex.new()


static func install() -> void:
	if _me != null or not OS.has_method("add_logger"):
		return
	_me = load("res://scripts/bug_log.gd").new()
	OS.add_logger(_me)


static func recent(n: int) -> Array:
	_lock.lock()
	var out := _lines.slice(maxi(0, _lines.size() - n))
	_lock.unlock()
	return out


static func errors(n: int) -> Array:
	_lock.lock()
	var out := _errs.slice(maxi(0, _errs.size() - n))
	_lock.unlock()
	return out


static func _push(arr: Array, line: String, keep: int) -> void:
	arr.append(line.substr(0, 400))
	if arr.size() > keep:
		arr.remove_at(0)


func _log_message(message: String, error: bool) -> void:
	var s := message.strip_edges(false, true)
	if s == "":
		return
	_lock.lock()
	for l in s.split("\n"):
		_push(_lines, l, KEEP)
	if error and s.contains("ERROR"):
		_push(_errs, s.get_slice("\n", 0), KEEP_ERR)
	_lock.unlock()


func _log_error(function: String, file: String, line: int, code: String, rationale: String, _editor_notify: bool,
		error_type: int, script_backtraces: Array) -> void:
	var kind: String = ["ERROR", "WARNING", "SCRIPT ERROR", "SHADER ERROR"][clampi(error_type, 0, 3)]
	var where := "%s:%d" % [file, line]
	# A script error's own place is the top GDScript frame, not the C++ function that reported it.
	if not script_backtraces.is_empty() and script_backtraces[0] is ScriptBacktrace and script_backtraces[0].get_frame_count() > 0:
		var bt: ScriptBacktrace = script_backtraces[0]
		where = "%s:%d (%s)" % [bt.get_frame_file(0), bt.get_frame_line(0), bt.get_frame_function(0)]
	else:
		where += " (%s)" % function
	var msg := "%s: %s @ %s" % [kind, rationale if rationale != "" else code, where]
	_lock.lock()
	_push(_lines, msg, KEEP)
	if error_type != 1:   # warnings aren't errors
		_push(_errs, msg, KEEP_ERR)
	_lock.unlock()


# ------------------------------------------------------------------ report files (one JSON line per report)

static func append_line(path: String, line: String) -> bool:
	var f := FileAccess.open(path, FileAccess.READ_WRITE) if FileAccess.file_exists(path) else FileAccess.open(path, FileAccess.WRITE)
	if f == null:
		push_warning("Can't write bug report to %s" % path)
		return false
	f.seek_end()
	f.store_line(line)
	f.close()
	return true


static func count_lines(path: String) -> int:
	if not FileAccess.file_exists(path):
		return 0
	var f := FileAccess.open(path, FileAccess.READ)
	if f == null:
		return 0
	var n := 0
	while not f.eof_reached():
		if f.get_line().strip_edges() != "":
			n += 1
	return n


## The newest `most` reports in a file (parsed), oldest first.
static func load_reports(path: String, most := 500) -> Array:
	var out: Array = []
	if not FileAccess.file_exists(path):
		return out
	var f := FileAccess.open(path, FileAccess.READ)
	while f != null and not f.eof_reached():
		var l := f.get_line().strip_edges()
		if l == "":
			continue
		var r = JSON.parse_string(l)
		if r is Dictionary:
			out.append(r)
			if out.size() > most:
				out.remove_at(0)
	return out
